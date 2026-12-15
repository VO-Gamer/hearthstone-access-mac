using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

namespace HearthstoneAccess.Patcher
{
    // hsa-patcher inspect <Assembly-CSharp.dll>
    //     Prints one word, then details: clean | rewrite | hsa | unknown
    // hsa-patcher patch <clean Assembly-CSharp.dll> <output.dll> [hooks.txt]
    //     Adds the bootstrap (and the install-time hooks listed in hooks.txt, see Hooks.cs). Refuses anything that isn't a clean game assembly with exactly one place to hook.
    // hsa-patcher refcheck <mod.dll> <game Managed dir> [more dirs]
    //     Every type and member the dll uses must exist in the game's own libraries (Unity's mscorlib is trimmed).
    // hsa-patcher verify <patched.dll>
    //     Checks the bootstrap is present and called exactly once, and that the file reads back cleanly.
    //
    // The bootstrap is called on return from Hearthstone.HearthstoneApplication.Awake. It loads
    // <Hearthstone folder>/Accessibility/HearthstoneAccess/HearthstoneAccess.dll and calls HearthstoneAccess.Entry.Start.
    // Everything is inside try/catch: if the mod is missing or broken the game runs normally and Player.log says why.
    internal static class Program
    {
        internal const string BootstrapType = "HearthstoneAccessBootstrap";
        internal const int BootstrapVersion = 4; // 3: PrefixResult (a skipping prefix can supply the return value); 4: call-site hooks
        private const string HookType = "Hearthstone.HearthstoneApplication";
        private const string HookMethod = "Awake";
        // From the game's Managed folder to <Hearthstone folder>/Accessibility/HearthstoneAccess/HearthstoneAccess.dll.
        // Mac: Hearthstone.app/Contents/Resources/Data/Managed. Windows (HSA_PLATFORM=windows): Hearthstone_Data/Managed.
        private const string MacModRelativePath = "../../../../../Accessibility/HearthstoneAccess/HearthstoneAccess.dll";
        private const string WindowsModRelativePath = "../../Accessibility/HearthstoneAccess/HearthstoneAccess.dll";

        private static string ModRelativePath => string.Equals(Environment.GetEnvironmentVariable("HSA_PLATFORM"), "windows", StringComparison.OrdinalIgnoreCase)
            ? WindowsModRelativePath : MacModRelativePath;

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 2 && args[0] == "inspect")
                {
                    return Inspect(args[1]);
                }
                if (args.Length == 2 && args[0] == "addon-hooks")
                {
                    return AddOnHooks(args[1]);
                }
                if ((args.Length == 3 || args.Length == 4) && args[0] == "patch")
                {
                    return Patch(args[1], args[2], args.Length == 4 ? args[3] : null);
                }
                if (args.Length == 2 && args[0] == "verify")
                {
                    return Verify(args[1]);
                }
                if (args.Length >= 3 && args[0] == "has")
                {
                    // hsa-patcher has <dll> Type.member ... : which names a binding needs are missing
                    var module = Read(args[1]);
                    int missing = 0;
                    // A plain name must be a field (the mod reads it with GetField); "method:Type.name" must be a method
                    // ("method:Type.name/2": one with 2 parameters, as the mod calls it by name and parameter count),
                    // "property:Type.name" a property with a setter and "get:Type.name" one with a getter.
                    // A name that exists as something else (a property, say) is reported, since reflection would miss it.
                    var names = args.Skip(2).ToList();
                    foreach (var entry in names)
                    {
                        bool wantMethod = entry.StartsWith("method:");
                        bool wantProperty = entry.StartsWith("property:");
                        bool wantGetter = entry.StartsWith("get:");
                        var name = wantMethod ? entry.Substring(7) : wantProperty ? entry.Substring(9) : wantGetter ? entry.Substring(4) : entry;
                        int parameters = -1;
                        int slash = name.LastIndexOf('/');
                        if (wantMethod && slash > name.LastIndexOf('.') && int.TryParse(name.Substring(slash + 1), out var count))
                        {
                            parameters = count;
                            name = name.Substring(0, slash);
                        }
                        int dot = name.LastIndexOf('.');
                        var type = module.GetType(name.Substring(0, dot));
                        var member = name.Substring(dot + 1);
                        bool found = false;
                        string other = null;
                        for (var t = type; t != null && !found; t = t.BaseType?.Resolve())
                        {
                            var field = t.Fields.FirstOrDefault(f => f.Name == member);
                            bool isMethod = t.Methods.Any(m => m.Name == member && (parameters < 0 || m.Parameters.Count == parameters));
                            bool otherCount = parameters >= 0 && !isMethod && t.Methods.Any(m => m.Name == member);
                            var prop = t.Properties.FirstOrDefault(pr => pr.Name == member);
                            if (field != null && !wantMethod && !wantProperty && Environment.GetEnvironmentVariable("HSA_TYPES") != null)
                            {
                                Console.WriteLine($"  {name}: {field.FieldType.FullName}");
                            }
                            found = wantMethod ? isMethod : wantProperty ? prop?.SetMethod != null : wantGetter ? prop?.GetMethod != null : field != null;
                            if (!found && other == null)
                            {
                                other = otherCount ? "a method with " + string.Join(" or ", t.Methods.Where(m => m.Name == member).Select(m => m.Parameters.Count.ToString()).Distinct()) + " parameters"
                                    : field != null ? "a field" : isMethod ? "a method" : prop != null ? "a property" + (prop.GetMethod != null ? $" (getter {prop.GetMethod.Name})" : "") : null;
                            }
                        }
                        if (type == null) { Console.WriteLine("MISSING type of " + name); missing++; }
                        else if (!found) { Console.WriteLine("MISSING " + entry + (other != null ? " (it is " + other + ")" : "")); missing++; }
                    }
                    Console.WriteLine($"{args.Length - 2 - missing} of {args.Length - 2} found");
                    return missing == 0 ? 0 : 8;
                }
                if (args.Length == 4 && args[0] == "ilcheck")
                {
                    return ILCheck.Run(args[1], args[2], args[3]);
                }
                if (args.Length >= 3 && args[0] == "refcheck")
                {
                    return RefCheck.Run(args[1], args.Skip(2).ToArray());
                }
                Console.Error.WriteLine("usage: hsa-patcher inspect <dll> | addon-hooks <add-on dll> | patch <clean dll> <out dll> | verify <dll>");
                return 2;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("error: " + (Environment.GetEnvironmentVariable("HSA_DEBUG") != null ? e.ToString() : e.Message));
                return 1;
            }
        }

        // hsa-patcher addon-hooks <add-on dll>: prints the hook list an add-on carries inside itself (the embedded
        // resource hsa-hooks.txt, in hooks.txt's format), or nothing. The installer adds these lines to hooks.txt, so
        // an add-on's hooks are in the game file only while the add-on is installed.
        internal const string AddOnHooksResource = "hsa-hooks.txt";

        private static int AddOnHooks(string path)
        {
            using (var module = ModuleDefinition.ReadModule(path))
            {
                foreach (var resource in module.Resources)
                {
                    if (resource is EmbeddedResource embedded && resource.Name == AddOnHooksResource)
                    {
                        using (var reader = new StreamReader(embedded.GetResourceStream()))
                        {
                            Console.Write(reader.ReadToEnd());
                        }
                    }
                }
            }
            return 0;
        }

        private static ModuleDefinition Read(string path)
        {
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            // The game's own libraries, for resolving mscorlib and UnityEngine from the game (never from .NET 8)
            var managed = Environment.GetEnvironmentVariable("HSA_MANAGED");
            if (!string.IsNullOrEmpty(managed))
            {
                resolver.AddSearchDirectory(managed);
            }
            return ModuleDefinition.ReadModule(path, new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate, InMemory = true });
        }

        internal enum Kind { Clean, Rewrite, Hsa, Unknown }

        internal static Kind Classify(ModuleDefinition module, out string detail)
        {
            if (module.GetType(BootstrapType) != null)
            {
                var field = module.GetType(BootstrapType).Fields.FirstOrDefault(f => f.Name == "Version");
                detail = "bootstrap version " + (field?.Constant ?? "?");
                return Kind.Rewrite;
            }
            if (module.GetType("Accessibility.AccessibilityMgr") != null || module.GetType("AccessibilityMgr") != null)
            {
                detail = "contains Hearthstone Access (the old mod)";
                return Kind.Hsa;
            }
            var hook = FindHook(module, out var why);
            if (hook == null)
            {
                detail = why;
                return Kind.Unknown;
            }
            detail = "game assembly, hook point found";
            return Kind.Clean;
        }

        private static MethodDefinition FindHook(ModuleDefinition module, out string why)
        {
            var type = module.GetType(HookType);
            if (type == null)
            {
                why = HookType + " not found";
                return null;
            }
            var candidates = type.Methods.Where(m => m.Name == HookMethod && !m.IsStatic && m.Parameters.Count == 0 &&
                m.ReturnType.FullName == "System.Void" && m.HasBody).ToList();
            if (candidates.Count != 1)
            {
                why = $"expected exactly one {HookType}.{HookMethod}(), found {candidates.Count}";
                return null;
            }
            var method = candidates[0];
            int returns = method.Body.Instructions.Count(i => i.OpCode == OpCodes.Ret);
            if (returns < 1)
            {
                why = "Awake has no return";
                return null;
            }
            // Structural check: Awake is where the application records its instance (as in 37.0)
            bool setsInstance = method.Body.Instructions.Any(i => i.OpCode == OpCodes.Stsfld && i.Operand is FieldReference f && f.Name == "s_instance");
            if (!setsInstance)
            {
                why = "Awake doesn't look like the expected startup method (no s_instance)";
                return null;
            }
            why = null;
            return method;
        }

        private static int Inspect(string path)
        {
            var module = Read(path);
            var kind = Classify(module, out var detail);
            Console.WriteLine(kind.ToString().ToLowerInvariant());
            Console.WriteLine("detail: " + detail);
            Console.WriteLine("mvid: " + module.Mvid);
            Console.WriteLine("md5: " + Md5(path));
            return 0;
        }

        private static int Patch(string input, string output, string hooksFile)
        {
            var specs = hooksFile != null ? Hooks.Parse(hooksFile) : new System.Collections.Generic.List<HookSpec>();
            var module = Read(input);
            var kind = Classify(module, out var detail);
            if (kind != Kind.Clean)
            {
                Console.Error.WriteLine($"refused: input is {kind.ToString().ToLowerInvariant()} ({detail}); a clean game assembly is required");
                return 3;
            }
            var hook = FindHook(module, out _);
            // Every listed hook must resolve to exactly one method before anything is changed. For a new game version
            // (HSA_SKIP_UNMATCHED=1, used when the background helper prepares an updated game) a hook that no longer
            // matches is left out and listed instead: the mod turns off just the feature that needed it.
            bool skipUnmatched = Environment.GetEnvironmentVariable("HSA_SKIP_UNMATCHED") == "1";
            var targets = new System.Collections.Generic.List<(HookSpec, MethodDefinition)>();
            var callSites = new System.Collections.Generic.Dictionary<HookSpec, (System.Collections.Generic.List<Instruction>, MethodReference)>();
            foreach (var spec in specs)
            {
                var m = Hooks.Resolve(module, spec, out var why);
                if (m != null && spec.CallSite)
                {
                    var sites = Hooks.FindCallSites(m, spec, out var callee, out why);
                    if (sites == null)
                    {
                        m = null;
                    }
                    else
                    {
                        callSites[spec] = (sites, callee);
                    }
                }
                if (m == null)
                {
                    if (skipUnmatched)
                    {
                        Console.WriteLine($"skipped: hook {spec} doesn't match: {why}");
                        continue;
                    }
                    Console.Error.WriteLine($"refused: hook {spec} doesn't match: {why}");
                    return 6;
                }
                targets.Add((spec, m));
            }
            specs = targets.Select(t => t.Item1).ToList();
            var boot = AddBootstrap(module);
            var bootType = boot.DeclaringType;
            Hooks.AddDispatch(module, bootType, out var callPrefix, out var callPostfix, out var takePrefixResult);
            bootType.Fields.Add(new FieldDefinition("Hooks", FieldAttributes.Public | FieldAttributes.Static | FieldAttributes.Literal | FieldAttributes.HasDefault, module.TypeSystem.String)
            { Constant = string.Join(",", specs.Select(sp => sp.Id)) });
            // Call sites first: they only change call instructions, which the prefixes and postfixes then leave alone
            foreach (var (spec, m) in targets.Where(t => t.Item1.CallSite))
            {
                var (sites, callee) = callSites[spec];
                Hooks.ApplyCallSite(m, spec, sites, callee, callPrefix, takePrefixResult);
                Console.WriteLine($"hooked: {spec}: {sites.Count} call(s)");
            }
            foreach (var (spec, m) in targets.Where(t => !t.Item1.CallSite))
            {
                Hooks.Apply(m, spec, callPrefix, callPostfix, takePrefixResult);
                Console.WriteLine("hooked: " + spec);
            }

            // Call it before every return of Awake
            hook.Body.SimplifyMacros();
            var il = hook.Body.GetILProcessor();
            var returns = hook.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList();
            foreach (var ret in returns)
            {
                Hooks.InsertBeforeRetargeting(hook.Body, il, ret, new[] { il.Create(OpCodes.Call, boot) });
            }
            hook.Body.OptimizeMacros();

            var tmp = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                module.Write(tmp);
                int status = Verify(tmp);
                if (status != 0) return status;
                File.Move(tmp, output, true);
                Console.WriteLine($"patched: bootstrap version {BootstrapVersion} called at {returns.Count} return(s) of {HookType}.{HookMethod}");
                return 0;
            }
            finally
            {
                File.Delete(tmp);
            }
        }

        private static MethodReference Import(ModuleDefinition module, string typeName, string method, params string[] parameterTypes)
        {
            var corlib = module.AssemblyResolver.Resolve((AssemblyNameReference)module.TypeSystem.CoreLibrary);
            var type = corlib.MainModule.GetType(typeName) ?? throw new InvalidOperationException(typeName + " not found in " + corlib.Name.Name);
            var def = type.Methods.FirstOrDefault(m => m.Name == method && m.Parameters.Count == parameterTypes.Length &&
                m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(parameterTypes))
                ?? throw new InvalidOperationException($"{typeName}.{method}({string.Join(",", parameterTypes)}) not found in {corlib.MainModule.FileName}; have: " +
                    string.Join("; ", type.Methods.Where(m => m.Name == method).Select(m => m.FullName)));
            return module.ImportReference(def);
        }

        private static MethodReference ImportUnityLog(ModuleDefinition module)
        {
            var unityRef = module.AssemblyReferences.FirstOrDefault(r => r.Name == "UnityEngine.CoreModule")
                ?? throw new InvalidOperationException("the game assembly doesn't reference UnityEngine.CoreModule");
            var unity = module.AssemblyResolver.Resolve(unityRef);
            var debug = unity.MainModule.GetType("UnityEngine.Debug") ?? throw new InvalidOperationException("UnityEngine.Debug not found");
            var log = debug.Methods.First(m => m.Name == "Log" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.Object");
            return module.ImportReference(log);
        }

        // HearthstoneAccessBootstrap.Boot():
        //   try {
        //     string path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(Bootstrap).Assembly.Location), REL));
        //     if (File.Exists(path)) Assembly.LoadFrom(path).GetType("HearthstoneAccess.Entry", true, false).GetMethod("Start").Invoke(null, null);
        //     else Debug.Log("[HearthstoneAccess] bootstrap: mod not found at " + path);
        //   } catch (Exception e) { Debug.Log("[HearthstoneAccess] bootstrap failed: " + e); }
        private static MethodDefinition AddBootstrap(ModuleDefinition module)
        {
            var ts = module.TypeSystem;
            var type = new TypeDefinition("", BootstrapType, TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.BeforeFieldInit, ts.Object);
            module.Types.Add(type);
            var version = new FieldDefinition("Version", FieldAttributes.Public | FieldAttributes.Static | FieldAttributes.Literal | FieldAttributes.HasDefault, ts.Int32) { Constant = BootstrapVersion };
            type.Fields.Add(version);
            var boot = new MethodDefinition("Boot", MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, ts.Void);
            type.Methods.Add(boot);

            var getTypeFromHandle = Import(module, "System.Type", "GetTypeFromHandle", "System.RuntimeTypeHandle");
            var getAssembly = Import(module, "System.Type", "get_Assembly");
            var getLocation = Import(module, "System.Reflection.Assembly", "get_Location");
            var getDirectoryName = Import(module, "System.IO.Path", "GetDirectoryName", "System.String");
            var combine = Import(module, "System.IO.Path", "Combine", "System.String", "System.String");
            var getFullPath = Import(module, "System.IO.Path", "GetFullPath", "System.String");
            var exists = Import(module, "System.IO.File", "Exists", "System.String");
            var loadFrom = Import(module, "System.Reflection.Assembly", "LoadFrom", "System.String");
            var getType = Import(module, "System.Reflection.Assembly", "GetType", "System.String", "System.Boolean", "System.Boolean");
            var getMethod = Import(module, "System.Type", "GetMethod", "System.String");
            var invoke = Import(module, "System.Reflection.MethodBase", "Invoke", "System.Object", "System.Object[]");
            var concat = Import(module, "System.String", "Concat", "System.Object", "System.Object");
            var exceptionType = module.ImportReference(module.AssemblyResolver.Resolve((AssemblyNameReference)ts.CoreLibrary).MainModule.GetType("System.Exception"));
            var log = ImportUnityLog(module);

            boot.Body.InitLocals = true;
            var pathVar = new VariableDefinition(ts.String);
            var exVar = new VariableDefinition(exceptionType);
            boot.Body.Variables.Add(pathVar);
            boot.Body.Variables.Add(exVar);
            var il = boot.Body.GetILProcessor();

            var end = il.Create(OpCodes.Ret);
            var notFound = il.Create(OpCodes.Ldstr, "[HearthstoneAccess] bootstrap: mod not found at ");
            var leaveTry = il.Create(OpCodes.Leave, end);

            var tryStart = il.Create(OpCodes.Ldtoken, type);
            il.Append(tryStart);
            il.Emit(OpCodes.Call, getTypeFromHandle);
            il.Emit(OpCodes.Callvirt, getAssembly);
            il.Emit(OpCodes.Callvirt, getLocation);
            il.Emit(OpCodes.Call, getDirectoryName);
            il.Emit(OpCodes.Ldstr, ModRelativePath);
            il.Emit(OpCodes.Call, combine);
            il.Emit(OpCodes.Call, getFullPath);
            il.Emit(OpCodes.Stloc, pathVar);
            il.Emit(OpCodes.Ldloc, pathVar);
            il.Emit(OpCodes.Call, exists);
            il.Emit(OpCodes.Brfalse, notFound);
            il.Emit(OpCodes.Ldloc, pathVar);
            il.Emit(OpCodes.Call, loadFrom);
            il.Emit(OpCodes.Ldstr, "HearthstoneAccess.Entry");
            il.Emit(OpCodes.Ldc_I4_1); // throwOnError
            il.Emit(OpCodes.Ldc_I4_0); // ignoreCase
            il.Emit(OpCodes.Callvirt, getType);
            il.Emit(OpCodes.Ldstr, "Start");
            il.Emit(OpCodes.Callvirt, getMethod);
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Callvirt, invoke);
            il.Emit(OpCodes.Pop);
            il.Emit(OpCodes.Leave, end);
            il.Append(notFound);
            il.Emit(OpCodes.Ldloc, pathVar);
            il.Emit(OpCodes.Call, concat);
            il.Emit(OpCodes.Call, log);
            il.Append(leaveTry);

            var catchStart = il.Create(OpCodes.Stloc, exVar);
            il.Append(catchStart);
            il.Emit(OpCodes.Ldstr, "[HearthstoneAccess] bootstrap failed: ");
            il.Emit(OpCodes.Ldloc, exVar);
            il.Emit(OpCodes.Call, concat);
            il.Emit(OpCodes.Call, log);
            il.Emit(OpCodes.Leave, end);
            il.Append(end);

            boot.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch)
            {
                CatchType = exceptionType,
                TryStart = tryStart,
                TryEnd = catchStart,
                HandlerStart = catchStart,
                HandlerEnd = end,
            });
            return boot;
        }

        private static int Verify(string path)
        {
            var module = Read(path);
            var kind = Classify(module, out var detail);
            if (kind != Kind.Rewrite)
            {
                Console.Error.WriteLine($"verify failed: {kind.ToString().ToLowerInvariant()} ({detail})");
                return 4;
            }
            var hook = FindHook(module, out _);
            var boot = module.GetType(BootstrapType).Methods.FirstOrDefault(m => m.Name == "Boot");
            if (hook == null || boot == null)
            {
                Console.Error.WriteLine("verify failed: hook or bootstrap method missing");
                return 4;
            }
            int calls = hook.Body.Instructions.Count(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference m && m.Name == "Boot" && m.DeclaringType.Name == BootstrapType);
            int returns = hook.Body.Instructions.Count(i => i.OpCode == OpCodes.Ret);
            if (calls < 1 || calls != returns)
            {
                Console.Error.WriteLine($"verify failed: {calls} bootstrap call(s) for {returns} return(s)");
                return 4;
            }
            // Every method body must read back (catches a corrupt write)
            int methods = 0;
            foreach (var t in module.GetTypes())
            {
                foreach (var m in t.Methods)
                {
                    if (m.HasBody)
                    {
                        _ = m.Body.Instructions.Count;
                        methods++;
                    }
                }
            }
            var hookIds = (module.GetType(BootstrapType).Fields.FirstOrDefault(f => f.Name == "Hooks")?.Constant as string ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries);
            int hookCalls = 0;
            foreach (var t in module.GetTypes())
            {
                if (t.Name == BootstrapType) continue;
                foreach (var m in t.Methods)
                {
                    if (!m.HasBody) continue;
                    hookCalls += m.Body.Instructions.Count(i => i.OpCode == OpCodes.Call && i.Operand is MethodReference r &&
                        ((r.DeclaringType.Name == BootstrapType && (r.Name == "CallPrefix" || r.Name == "CallPostfix")) || r.Name.StartsWith(Hooks.ShimPrefix)));
                }
            }
            if (hookIds.Length > 0 && hookCalls < hookIds.Length)
            {
                Console.Error.WriteLine($"verify failed: {hookIds.Length} hooks listed but {hookCalls} hook calls found");
                return 4;
            }
            Console.WriteLine($"verified: {detail}, {calls} call(s) in {HookType}.{HookMethod}, {hookIds.Length} hook(s) with {hookCalls} call site(s), {methods} method bodies read back, md5 {Md5(path)}");
            return 0;
        }

        private static string Md5(string path)
        {
            using var md5 = MD5.Create();
            using var stream = File.OpenRead(path);
            return string.Concat(md5.ComputeHash(stream).Select(b => b.ToString("x2")));
        }
    }
}
