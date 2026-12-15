using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

namespace HearthstoneAccess.Patcher
{
    // Install-time hooks: what Harmony does at runtime, done once when the game file is patched. Harmony can't run in
    // this game (Unity's trimmed mscorlib has no MethodBase.GetMethodBody, and native detours on Apple Silicon Mono
    // fight W^X), but adding calls with Cecil works on any CPU and needs nothing from the runtime.
    //
    // hooks.txt, one hook per line (tab separated, # comments):
    //   id    kind    Type.Full.Name    Method    param types (comma separated, "-" for none)
    // kind: prefix (may skip the original; a skipped non-void method returns the value the prefix supplied through the
    //   bootstrap's PrefixResult, or its type's default), postfix (sees the
    // result), or both. Each line must match exactly one method, else nothing is patched.
    //
    // At runtime the hooked method calls HearthstoneAccessBootstrap.CallPrefix(id, this, args) / CallPostfix(id, this,
    // args, result). Those forward to delegates the mod sets (Prefix/Postfix fields), inside try/catch, so a missing or
    // broken mod never changes what the game does.
    internal sealed class HookSpec
    {
        public string Id;
        public bool Prefix;
        public bool Postfix;
        public string Type;
        public string Method;
        public string[] Params;

        public override string ToString() => $"{Id} ({Type}.{Method}({string.Join(",", Params)}))";
    }

    internal static class Hooks
    {
        internal static List<HookSpec> Parse(string path)
        {
            var list = new List<HookSpec>();
            var lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                var raw = lines[i];
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#"))
                {
                    continue;
                }
                var parts = raw.Split('\t').Select(p => p.Trim()).ToArray();
                string location = $"{Path.GetFileName(path)}:{i + 1}";
                if (parts.Length != 5 || parts.Any(string.IsNullOrEmpty))
                {
                    throw new InvalidOperationException($"{location}: expected 5 non-empty tab-separated fields");
                }
                if (parts[1] != "prefix" && parts[1] != "postfix" && parts[1] != "both")
                {
                    throw new InvalidOperationException($"{location}: invalid hook kind '{parts[1]}'");
                }
                if (parts[0].Contains(','))
                {
                    throw new InvalidOperationException($"{location}: hook ids cannot contain commas");
                }
                list.Add(new HookSpec
                {
                    Id = parts[0],
                    Prefix = parts[1] == "prefix" || parts[1] == "both",
                    Postfix = parts[1] == "postfix" || parts[1] == "both",
                    Type = parts[2],
                    Method = parts[3],
                    Params = parts[4] == "-" ? new string[0] : parts[4].Split(',').Select(p => p.Trim()).ToArray(),
                });
            }
            if (list.Select(h => h.Id).Distinct().Count() != list.Count)
            {
                throw new InvalidOperationException("hooks.txt: duplicate hook id");
            }
            return list;
        }

        internal static MethodDefinition Resolve(ModuleDefinition module, HookSpec spec, out string why)
        {
            var type = module.GetType(spec.Type);
            if (type == null)
            {
                why = "type not found";
                return null;
            }
            var matches = type.Methods.Where(m => m.Name == spec.Method && m.HasBody && m.Parameters.Count == spec.Params.Length &&
                m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(spec.Params)).ToList();
            if (matches.Count != 1)
            {
                var have = type.Methods.Where(m => m.Name == spec.Method).Select(m => "(" + string.Join(",", m.Parameters.Select(p => p.ParameterType.FullName)) + ")");
                why = $"{matches.Count} matches; overloads: {string.Join(" ", have)}";
                return null;
            }
            // Generic methods are fine (their generic-typed arguments and results are boxed, which is valid for any
            // type); methods of generic types aren't hooked
            if (matches[0].DeclaringType.HasGenericParameters)
            {
                why = "methods of generic types aren't supported";
                return null;
            }
            why = null;
            return matches[0];
        }

        // Adds the delegate types, fields and CallPrefix/CallPostfix to the bootstrap class
        internal static void AddDispatch(ModuleDefinition module, TypeDefinition boot, out MethodDefinition callPrefix, out MethodDefinition callPostfix, out MethodDefinition takePrefixResult)
        {
            var ts = module.TypeSystem;
            var corlib = module.AssemblyResolver.Resolve((AssemblyNameReference)ts.CoreLibrary).MainModule;
            var multicast = module.ImportReference(corlib.GetType("System.MulticastDelegate"));
            var objectArray = new ArrayType(ts.Object);

            TypeDefinition MakeDelegate(string name, TypeReference ret, params (string, TypeReference)[] ps)
            {
                var d = new TypeDefinition("", name, TypeAttributes.NestedPublic | TypeAttributes.Sealed, multicast);
                var ctor = new MethodDefinition(".ctor", MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, ts.Void)
                { ImplAttributes = MethodImplAttributes.Runtime };
                ctor.Parameters.Add(new ParameterDefinition("object", ParameterAttributes.None, ts.Object));
                ctor.Parameters.Add(new ParameterDefinition("method", ParameterAttributes.None, ts.IntPtr));
                d.Methods.Add(ctor);
                var invoke = new MethodDefinition("Invoke", MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.NewSlot | MethodAttributes.Virtual, ret)
                { ImplAttributes = MethodImplAttributes.Runtime };
                foreach (var (n, t) in ps)
                {
                    invoke.Parameters.Add(new ParameterDefinition(n, ParameterAttributes.None, t));
                }
                d.Methods.Add(invoke);
                boot.NestedTypes.Add(d);
                return d;
            }

            var prefixType = MakeDelegate("PrefixHandler", ts.Boolean, ("id", ts.String), ("instance", ts.Object), ("args", objectArray));
            var postfixType = MakeDelegate("PostfixHandler", ts.Void, ("id", ts.String), ("instance", ts.Object), ("args", objectArray), ("result", ts.Object));
            var prefixField = new FieldDefinition("Prefix", FieldAttributes.Public | FieldAttributes.Static, prefixType);
            var postfixField = new FieldDefinition("Postfix", FieldAttributes.Public | FieldAttributes.Static, postfixType);
            boot.Fields.Add(prefixField);
            boot.Fields.Add(postfixField);

            var exceptionType = module.ImportReference(corlib.GetType("System.Exception"));

            // static bool CallPrefix(string id, object instance, object[] args) { var h = Prefix; if (h == null) return false; try { return h(...); } catch { return false; } }
            callPrefix = new MethodDefinition("CallPrefix", MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, ts.Boolean);
            callPrefix.Parameters.Add(new ParameterDefinition("id", ParameterAttributes.None, ts.String));
            callPrefix.Parameters.Add(new ParameterDefinition("instance", ParameterAttributes.None, ts.Object));
            callPrefix.Parameters.Add(new ParameterDefinition("args", ParameterAttributes.None, objectArray));
            boot.Methods.Add(callPrefix);
            EmitGuardedCall(callPrefix, prefixField, prefixType.Methods.First(m => m.Name == "Invoke"), exceptionType, 3, true);

            // public static object PrefixResult: a value a prefix gives a method it skips (taken and cleared by the
            // skipped method; null means the type's default). Calls on other threads use a separate slot.
            var resultField = new FieldDefinition("PrefixResult", FieldAttributes.Public | FieldAttributes.Static, ts.Object);
            var threadStaticCtor = corlib.GetType("System.ThreadStaticAttribute").Methods.Single(m => m.IsConstructor && !m.HasParameters);
            resultField.CustomAttributes.Add(new CustomAttribute(module.ImportReference(threadStaticCtor)));
            boot.Fields.Add(resultField);
            takePrefixResult = new MethodDefinition("TakePrefixResult", MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, ts.Object);
            boot.Methods.Add(takePrefixResult);
            var take = takePrefixResult.Body.GetILProcessor();
            take.Emit(OpCodes.Ldsfld, resultField);
            take.Emit(OpCodes.Ldnull);
            take.Emit(OpCodes.Stsfld, resultField);
            take.Emit(OpCodes.Ret);

            callPostfix = new MethodDefinition("CallPostfix", MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, ts.Void);
            callPostfix.Parameters.Add(new ParameterDefinition("id", ParameterAttributes.None, ts.String));
            callPostfix.Parameters.Add(new ParameterDefinition("instance", ParameterAttributes.None, ts.Object));
            callPostfix.Parameters.Add(new ParameterDefinition("args", ParameterAttributes.None, objectArray));
            callPostfix.Parameters.Add(new ParameterDefinition("result", ParameterAttributes.None, ts.Object));
            boot.Methods.Add(callPostfix);
            EmitGuardedCall(callPostfix, postfixField, postfixType.Methods.First(m => m.Name == "Invoke"), exceptionType, 4, false);
        }

        private static void EmitGuardedCall(MethodDefinition method, FieldDefinition field, MethodDefinition invoke, TypeReference exceptionType, int argCount, bool returnsBool)
        {
            var ts = method.Module.TypeSystem;
            method.Body.InitLocals = true;
            var handler = new VariableDefinition(field.FieldType);
            method.Body.Variables.Add(handler);
            VariableDefinition result = null;
            if (returnsBool)
            {
                result = new VariableDefinition(ts.Boolean);
                method.Body.Variables.Add(result);
            }
            var il = method.Body.GetILProcessor();
            var end = returnsBool ? il.Create(OpCodes.Ldloc, result) : il.Create(OpCodes.Ret);
            il.Emit(OpCodes.Ldsfld, field);
            il.Emit(OpCodes.Stloc, handler);
            il.Emit(OpCodes.Ldloc, handler);
            il.Emit(OpCodes.Brfalse, end);
            var tryStart = il.Create(OpCodes.Ldloc, handler);
            il.Append(tryStart);
            for (int i = 0; i < argCount; i++)
            {
                il.Emit(OpCodes.Ldarg, method.Parameters[i]);
            }
            il.Emit(OpCodes.Callvirt, invoke);
            if (returnsBool)
            {
                il.Emit(OpCodes.Stloc, result);
            }
            il.Emit(OpCodes.Leave, end);
            var catchStart = il.Create(OpCodes.Pop);
            il.Append(catchStart);
            if (returnsBool)
            {
                il.Emit(OpCodes.Ldc_I4_0);
                il.Emit(OpCodes.Stloc, result);
            }
            il.Emit(OpCodes.Leave, end);
            il.Append(end);
            if (returnsBool)
            {
                il.Emit(OpCodes.Ret);
            }
            method.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch)
            {
                CatchType = exceptionType,
                TryStart = tryStart,
                TryEnd = catchStart,
                HandlerStart = catchStart,
                HandlerEnd = end,
            });
        }

        // Builds "new object[] { arg0, arg1, ... }" (by-ref and pointer arguments are passed as null)
        private static void EmitArgs(ILProcessor il, MethodDefinition target, List<Instruction> into)
        {
            var module = target.Module;
            into.Add(il.Create(OpCodes.Ldc_I4, target.Parameters.Count));
            into.Add(il.Create(OpCodes.Newarr, module.TypeSystem.Object));
            for (int i = 0; i < target.Parameters.Count; i++)
            {
                var p = target.Parameters[i];
                into.Add(il.Create(OpCodes.Dup));
                into.Add(il.Create(OpCodes.Ldc_I4, i));
                if (p.ParameterType.IsByReference || p.ParameterType.IsPointer)
                {
                    into.Add(il.Create(OpCodes.Ldnull));
                }
                else
                {
                    into.Add(il.Create(OpCodes.Ldarg, p));
                    if (p.ParameterType.IsValueType || p.ParameterType.IsGenericParameter)
                    {
                        into.Add(il.Create(OpCodes.Box, p.ParameterType));
                    }
                }
                into.Add(il.Create(OpCodes.Stelem_Ref));
            }
        }

        private static Instruction This(ILProcessor il, MethodDefinition target) =>
            target.IsStatic ? il.Create(OpCodes.Ldnull) : il.Create(OpCodes.Ldarg_0);

        internal static void Apply(MethodDefinition target, HookSpec spec, MethodReference callPrefix, MethodReference callPostfix, MethodReference takePrefixResult)
        {
            var body = target.Body;
            var il = body.GetILProcessor();
            var module = target.Module;
            bool isVoid = target.ReturnType.FullName == "System.Void";
            body.InitLocals = true;
            body.SimplifyMacros(); // long branch forms, so inserted code can't push a short branch out of range

            if (spec.Postfix)
            {
                VariableDefinition result = null;
                if (!isVoid)
                {
                    result = new VariableDefinition(target.ReturnType);
                    body.Variables.Add(result);
                }
                foreach (var ret in body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
                {
                    var seq = new List<Instruction>();
                    if (!isVoid)
                    {
                        seq.Add(il.Create(OpCodes.Stloc, result));
                    }
                    seq.Add(il.Create(OpCodes.Ldstr, spec.Id));
                    seq.Add(This(il, target));
                    EmitArgs(il, target, seq);
                    if (isVoid)
                    {
                        seq.Add(il.Create(OpCodes.Ldnull));
                    }
                    else
                    {
                        seq.Add(il.Create(OpCodes.Ldloc, result));
                        if (target.ReturnType.IsValueType || target.ReturnType.IsGenericParameter)
                        {
                            seq.Add(il.Create(OpCodes.Box, target.ReturnType));
                        }
                    }
                    seq.Add(il.Create(OpCodes.Call, callPostfix));
                    if (!isVoid)
                    {
                        seq.Add(il.Create(OpCodes.Ldloc, result));
                    }
                    InsertBeforeRetargeting(body, il, ret, seq);
                }
            }

            if (spec.Prefix)
            {
                var first = body.Instructions[0];
                var seq = new List<Instruction>
                {
                    il.Create(OpCodes.Ldstr, spec.Id),
                    This(il, target),
                };
                EmitArgs(il, target, seq);
                seq.Add(il.Create(OpCodes.Call, callPrefix));
                seq.Add(il.Create(OpCodes.Brfalse, first));
                if (!isVoid)
                {
                    // A value the prefix supplied (Hooks.SkipWith in the mod), else the type's default
                    var supplied = new VariableDefinition(module.TypeSystem.Object);
                    body.Variables.Add(supplied);
                    var useDefault = il.Create(OpCodes.Nop);
                    seq.Add(il.Create(OpCodes.Call, takePrefixResult));
                    seq.Add(il.Create(OpCodes.Stloc, supplied));
                    seq.Add(il.Create(OpCodes.Ldloc, supplied));
                    seq.Add(il.Create(OpCodes.Brfalse, useDefault));
                    seq.Add(il.Create(OpCodes.Ldloc, supplied));
                    seq.Add(il.Create(OpCodes.Unbox_Any, target.ReturnType));
                    seq.Add(il.Create(OpCodes.Ret));
                    seq.Add(useDefault);
                    if (target.ReturnType.IsValueType || target.ReturnType.IsGenericParameter)
                    {
                        var def = new VariableDefinition(target.ReturnType);
                        body.Variables.Add(def);
                        seq.Add(il.Create(OpCodes.Ldloca, def));
                        seq.Add(il.Create(OpCodes.Initobj, target.ReturnType));
                        seq.Add(il.Create(OpCodes.Ldloc, def));
                    }
                    else
                    {
                        seq.Add(il.Create(OpCodes.Ldnull));
                    }
                }
                seq.Add(il.Create(OpCodes.Ret));
                // Inserted before the original first instruction; nothing branches to the new code, so the
                // original body (including branches back to its start) is unchanged.
                foreach (var ins in seq)
                {
                    il.InsertBefore(first, ins);
                }
            }
            body.OptimizeMacros();
        }

        // Inserts code before a ret so that anything that jumped to the ret now runs the inserted code first
        internal static void InsertBeforeRetargeting(MethodBody body, ILProcessor il, Instruction ret, IReadOnlyList<Instruction> seq)
        {
            var head = seq[0];
            foreach (var ins in body.Instructions)
            {
                if (ins.Operand == ret)
                {
                    ins.Operand = head;
                }
                else if (ins.Operand is Instruction[] targets)
                {
                    for (int i = 0; i < targets.Length; i++)
                    {
                        if (targets[i] == ret) targets[i] = head;
                    }
                }
            }
            foreach (var h in body.ExceptionHandlers)
            {
                if (h.TryStart == ret) h.TryStart = head;
                if (h.TryEnd == ret) h.TryEnd = head;
                if (h.HandlerEnd == ret) h.HandlerEnd = head;
                if (h.HandlerStart == ret) h.HandlerStart = head;
                if (h.FilterStart == ret) h.FilterStart = head;
            }
            foreach (var ins in seq)
            {
                il.InsertBefore(ret, ins);
            }
        }
    }
}
