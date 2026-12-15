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
    // kind call (bootstrap version 4), two more fields:
    //   id    call    Type.Full.Name    Method    param types    Callee.Type::CalleeMethod[#count]    callee param types
    // Every call to that one callee inside that one method goes through a shim instead: a private static method added
    // to the caller's own class (HearthstoneAccess_Site_<id>), so it may call what the caller may, private methods
    // included. The
    // shim asks the mod first (CallPrefix with the callee's instance and arguments, the same as a prefix on the
    // callee): when the mod answers, the shim writes back the by-ref (out and ref) arguments the mod put in the args
    // array, and returns the value it supplied (PrefixResult); otherwise, or if anything in that goes wrong, it makes
    // the original call. So the mod can answer one question the game asks in one place (where a dropped card lands)
    // without a prefix on a method the game calls every frame from everywhere. "#count": the method must contain
    // exactly that many such calls, else the hook doesn't match (after a game update it's then left out, as an
    // unmatched hook is).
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
        // kind call: the callee whose calls inside Type.Method go through a shim
        public bool CallSite;
        public string CalleeType;
        public string CalleeMethod;
        public string[] CalleeParams;
        public int CalleeCount; // 0: any number (at least one)

        public override string ToString() => CallSite
            ? $"{Id} (calls to {CalleeType}::{CalleeMethod}({string.Join(",", CalleeParams)}) in {Type}.{Method}({string.Join(",", Params)}))"
            : $"{Id} ({Type}.{Method}({string.Join(",", Params)}))";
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
                bool callSite = parts.Length > 1 && parts[1] == "call";
                int fields = callSite ? 7 : 5;
                if (parts.Length != fields || parts.Any(string.IsNullOrEmpty))
                {
                    throw new InvalidOperationException($"{location}: expected {fields} non-empty tab-separated fields");
                }
                if (!callSite && parts[1] != "prefix" && parts[1] != "postfix" && parts[1] != "both")
                {
                    throw new InvalidOperationException($"{location}: invalid hook kind '{parts[1]}'");
                }
                if (parts[0].Contains(','))
                {
                    throw new InvalidOperationException($"{location}: hook ids cannot contain commas");
                }
                var spec = new HookSpec
                {
                    Id = parts[0],
                    Prefix = parts[1] == "prefix" || parts[1] == "both",
                    Postfix = parts[1] == "postfix" || parts[1] == "both",
                    Type = parts[2],
                    Method = parts[3],
                    Params = ParamList(parts[4]),
                };
                if (callSite)
                {
                    var callee = parts[5];
                    int hash = callee.LastIndexOf('#');
                    if (hash >= 0)
                    {
                        if (!int.TryParse(callee.Substring(hash + 1), out spec.CalleeCount) || spec.CalleeCount < 1)
                        {
                            throw new InvalidOperationException($"{location}: invalid call count in '{callee}'");
                        }
                        callee = callee.Substring(0, hash);
                    }
                    int separator = callee.IndexOf("::", StringComparison.Ordinal);
                    if (separator <= 0 || separator + 2 >= callee.Length)
                    {
                        throw new InvalidOperationException($"{location}: the callee must be Type::Method, not '{callee}'");
                    }
                    spec.CallSite = true;
                    spec.CalleeType = callee.Substring(0, separator);
                    spec.CalleeMethod = callee.Substring(separator + 2);
                    spec.CalleeParams = ParamList(parts[6]);
                }
                list.Add(spec);
            }
            if (list.Select(h => h.Id).Distinct().Count() != list.Count)
            {
                throw new InvalidOperationException("hooks.txt: duplicate hook id");
            }
            return list;
        }

        private static string[] ParamList(string field) => field == "-" ? new string[0] : field.Split(',').Select(p => p.Trim()).ToArray();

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

        private static bool IsValue(TypeReference type)
        {
            if (type.IsValueType || type.IsGenericParameter)
            {
                return true;
            }
            try
            {
                return type.Resolve()?.IsValueType ?? false;
            }
            catch (AssemblyResolutionException)
            {
                return false;
            }
        }

        // kind call: the calls to the callee inside the caller, or null and why not
        internal static List<Instruction> FindCallSites(MethodDefinition caller, HookSpec spec, out MethodReference callee, out string why)
        {
            callee = null;
            var sites = caller.Body.Instructions.Where(i => (i.OpCode.Code == Code.Call || i.OpCode.Code == Code.Callvirt) &&
                i.Operand is MethodReference r && !(r is GenericInstanceMethod) && r.Name == spec.CalleeMethod &&
                r.DeclaringType.FullName == spec.CalleeType &&
                r.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(spec.CalleeParams)).ToList();
            if (sites.Count == 0)
            {
                var other = caller.Body.Instructions.Select(i => i.Operand).OfType<MethodReference>()
                    .Where(r => r.Name == spec.CalleeMethod && r.DeclaringType.FullName == spec.CalleeType)
                    .Select(r => "(" + string.Join(",", r.Parameters.Select(p => p.ParameterType.FullName)) + ")").Distinct();
                why = $"no calls to {spec.CalleeType}::{spec.CalleeMethod}({string.Join(",", spec.CalleeParams)}) in it; overloads called: {string.Join(" ", other)}";
                return null;
            }
            if (spec.CalleeCount > 0 && sites.Count != spec.CalleeCount)
            {
                why = $"{sites.Count} calls to {spec.CalleeType}::{spec.CalleeMethod} in it, expected {spec.CalleeCount}";
                return null;
            }
            callee = (MethodReference)sites[0].Operand;
            var code = sites[0].OpCode.Code;
            if (sites.Any(s => s.OpCode.Code != code))
            {
                why = "the callee is called both with call and callvirt";
                return null;
            }
            if (sites.Any(s => s.Previous != null && (s.Previous.OpCode.Code == Code.Constrained || s.Previous.OpCode.Code == Code.Tail || s.Previous.OpCode.Code == Code.Readonly)))
            {
                why = "a call has a constrained., tail. or readonly. prefix";
                return null;
            }
            if (callee.DeclaringType.IsGenericInstance || callee.HasGenericParameters || callee.ReturnType.IsByReference ||
                callee.Parameters.Any(p => p.ParameterType.IsPointer || p.ParameterType.ContainsGenericParameter))
            {
                why = "generic callees, pointers and by-ref returns aren't supported";
                return null;
            }
            if (callee.HasThis && IsValue(callee.DeclaringType))
            {
                why = "instance methods of value types aren't supported";
                return null;
            }
            why = null;
            return sites;
        }

        internal const string ShimPrefix = "HearthstoneAccess_Site_";

        // kind call: adds the shim to the caller's class and sends the calls through it:
        //   private static R HearthstoneAccess_Site_<id>(T self, P1 p1, ..., ref Pk pk, ...)
        //   {
        //       object[] args = { p1, ..., pk (current value), ... };
        //       if (CallPrefix(id, self, args))
        //       {
        //           try { object r = TakePrefixResult(); result = r != null ? (R)r : default; *pk = (Pk)args[k] for each by-ref
        //                 argument the mod set (not null); return result; }
        //           catch { }
        //       }
        //       return self.Callee(p1, ...);   (call or callvirt, as the game called it)
        //   }
        internal static void ApplyCallSite(MethodDefinition caller, HookSpec spec, List<Instruction> sites, MethodReference callee, MethodReference callPrefix, MethodReference takePrefixResult)
        {
            var host = caller.DeclaringType;
            var module = caller.Module;
            var ts = module.TypeSystem;
            var corlib = module.AssemblyResolver.Resolve((AssemblyNameReference)ts.CoreLibrary).MainModule;
            var exceptionType = module.ImportReference(corlib.GetType("System.Exception"));
            var name = ShimPrefix + new string(spec.Id.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
            while (host.Methods.Any(m => m.Name == name))
            {
                name += "_";
            }
            var returnType = callee.ReturnType;
            bool isVoid = returnType.FullName == "System.Void";

            var shim = new MethodDefinition(name, MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig, returnType);
            int offset = callee.HasThis ? 1 : 0;
            if (callee.HasThis)
            {
                shim.Parameters.Add(new ParameterDefinition("self", ParameterAttributes.None, callee.DeclaringType));
            }
            for (int k = 0; k < callee.Parameters.Count; k++)
            {
                shim.Parameters.Add(new ParameterDefinition("p" + k, ParameterAttributes.None, callee.Parameters[k].ParameterType));
            }
            host.Methods.Add(shim);

            var body = shim.Body;
            body.InitLocals = true;
            var args = new VariableDefinition(new ArrayType(ts.Object));
            var item = new VariableDefinition(ts.Object);
            body.Variables.Add(args);
            body.Variables.Add(item);
            VariableDefinition result = null;
            if (!isVoid)
            {
                result = new VariableDefinition(returnType);
                body.Variables.Add(result);
            }
            var il = body.GetILProcessor();

            // The arguments, boxed (a by-ref argument as its current value)
            il.Emit(OpCodes.Ldc_I4, callee.Parameters.Count);
            il.Emit(OpCodes.Newarr, ts.Object);
            il.Emit(OpCodes.Stloc, args);
            for (int k = 0; k < callee.Parameters.Count; k++)
            {
                var p = shim.Parameters[k + offset];
                il.Emit(OpCodes.Ldloc, args);
                il.Emit(OpCodes.Ldc_I4, k);
                il.Emit(OpCodes.Ldarg, p);
                var type = p.ParameterType;
                if (type is ByReferenceType byRef)
                {
                    type = byRef.ElementType;
                    il.Emit(OpCodes.Ldobj, type);
                }
                if (IsValue(type))
                {
                    il.Emit(OpCodes.Box, type);
                }
                il.Emit(OpCodes.Stelem_Ref);
            }
            il.Emit(OpCodes.Ldstr, spec.Id);
            if (callee.HasThis)
            {
                il.Emit(OpCodes.Ldarg_0);
            }
            else
            {
                il.Emit(OpCodes.Ldnull);
            }
            il.Emit(OpCodes.Ldloc, args);
            il.Emit(OpCodes.Call, callPrefix);
            var original = il.Create(OpCodes.Nop);
            il.Emit(OpCodes.Brfalse, original);

            // The mod answered: its result and by-ref arguments, guarded (a wrong type falls back to the original call)
            var end = isVoid ? il.Create(OpCodes.Ret) : il.Create(OpCodes.Ldloc, result);
            var tryStart = il.Create(OpCodes.Call, takePrefixResult);
            il.Append(tryStart);
            il.Emit(OpCodes.Stloc, item);
            if (!isVoid)
            {
                var useDefault = il.Create(OpCodes.Nop);
                var stored = il.Create(OpCodes.Nop);
                il.Emit(OpCodes.Ldloc, item);
                il.Emit(OpCodes.Brfalse, useDefault);
                il.Emit(OpCodes.Ldloc, item);
                il.Emit(OpCodes.Unbox_Any, returnType);
                il.Emit(OpCodes.Stloc, result);
                il.Emit(OpCodes.Br, stored);
                il.Append(useDefault);
                if (IsValue(returnType))
                {
                    il.Emit(OpCodes.Ldloca, result);
                    il.Emit(OpCodes.Initobj, returnType);
                }
                else
                {
                    il.Emit(OpCodes.Ldnull);
                    il.Emit(OpCodes.Stloc, result);
                }
                il.Append(stored);
            }
            for (int k = 0; k < callee.Parameters.Count; k++)
            {
                var p = shim.Parameters[k + offset];
                if (!(p.ParameterType is ByReferenceType byRef))
                {
                    continue;
                }
                var skip = il.Create(OpCodes.Nop);
                il.Emit(OpCodes.Ldloc, args);
                il.Emit(OpCodes.Ldc_I4, k);
                il.Emit(OpCodes.Ldelem_Ref);
                il.Emit(OpCodes.Stloc, item);
                il.Emit(OpCodes.Ldloc, item);
                il.Emit(OpCodes.Brfalse, skip);
                il.Emit(OpCodes.Ldarg, p);
                il.Emit(OpCodes.Ldloc, item);
                if (IsValue(byRef.ElementType))
                {
                    il.Emit(OpCodes.Unbox_Any, byRef.ElementType);
                }
                else
                {
                    il.Emit(OpCodes.Castclass, byRef.ElementType);
                }
                il.Emit(OpCodes.Stobj, byRef.ElementType);
                il.Append(skip);
            }
            il.Emit(OpCodes.Leave, end);
            var catchStart = il.Create(OpCodes.Pop);
            il.Append(catchStart);
            il.Emit(OpCodes.Leave, original);
            il.Append(end);
            if (!isVoid)
            {
                il.Emit(OpCodes.Ret);
            }

            // The game's own call
            il.Append(original);
            for (int k = 0; k < shim.Parameters.Count; k++)
            {
                il.Emit(OpCodes.Ldarg, shim.Parameters[k]);
            }
            il.Emit(sites[0].OpCode.Code == Code.Callvirt ? OpCodes.Callvirt : OpCodes.Call, callee);
            il.Emit(OpCodes.Ret);
            body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch)
            {
                CatchType = exceptionType,
                TryStart = tryStart,
                TryEnd = catchStart,
                HandlerStart = catchStart,
                HandlerEnd = end,
            });
            body.OptimizeMacros();

            // The calls go to the shim: same arguments on the stack (the instance first), same result
            foreach (var site in sites)
            {
                site.OpCode = OpCodes.Call;
                site.Operand = shim;
            }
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
