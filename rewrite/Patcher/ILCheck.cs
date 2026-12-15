using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using ILVerify;

namespace HearthstoneAccess.Patcher
{
    // hsa-patcher ilcheck <patched dll> <clean dll> <game Managed dir>
    // Runs Microsoft's IL verifier on every method the patcher added or changed, and on the same methods in the clean
    // file, and fails if the patched code has any problem the original didn't (stack imbalance, bad branch, wrong types).
    internal static class ILCheck
    {
        private sealed class Resolver : IResolver, IDisposable
        {
            private readonly Dictionary<string, PEReader> m_cache = new Dictionary<string, PEReader>(StringComparer.OrdinalIgnoreCase);
            private readonly string[] m_dirs;
            private readonly string m_mainName;
            private readonly PEReader m_main;

            public Resolver(string[] dirs, string mainName, PEReader main)
            {
                m_dirs = dirs;
                m_mainName = mainName;
                m_main = main;
            }

            public PEReader ResolveAssembly(AssemblyName name)
            {
                if (string.Equals(name.Name, m_mainName, StringComparison.OrdinalIgnoreCase)) return m_main;
                if (m_cache.TryGetValue(name.Name, out var r)) return r;
                foreach (var d in m_dirs)
                {
                    var p = Path.Combine(d, name.Name + ".dll");
                    if (File.Exists(p))
                    {
                        r = new PEReader(File.OpenRead(p));
                        m_cache[name.Name] = r;
                        return r;
                    }
                }
                return null;
            }

            public PEReader ResolveModule(AssemblyName referencingModule, string fileName) => null;

            public void Dispose()
            {
                foreach (var reader in m_cache.Values) reader.Dispose();
            }
        }

        private static List<string> VerifyAll(string file, string managed, IEnumerable<Mono.Cecil.MethodDefinition> methods)
        {
            using var pe = new PEReader(File.OpenRead(file));
            using var resolver = new Resolver(new[] { managed }, "Assembly-CSharp", pe);
            var verifier = new Verifier(resolver, new VerifierOptions { SanityChecks = true });
            verifier.SetSystemModuleName(new AssemblyName("mscorlib"));
            var errors = new List<string>();
            foreach (var method in methods)
            {
                var handle = MetadataTokens.MethodDefinitionHandle((int)method.MetadataToken.RID);
                foreach (var r in verifier.Verify(pe, handle))
                {
                    errors.Add(method.FullName + ": " + r.Code + " " + string.Format(r.Message ?? "", r.Args ?? Array.Empty<object>()));
                }
            }
            return errors;
        }

        internal static int Run(string patched, string clean, string managed)
        {
            // Methods to check: everything in the bootstrap class, and every method of the game that now calls it or a
            // call-site shim (the shims themselves call it)
            using var module = Mono.Cecil.ModuleDefinition.ReadModule(patched);
            using var original = Mono.Cecil.ModuleDefinition.ReadModule(clean);
            var bootstrap = module.GetType(Program.BootstrapType);
            var changed = module.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody &&
                m.Body.Instructions.Any(i => i.Operand is Mono.Cecil.MethodReference r && (r.DeclaringType.FullName == Program.BootstrapType || r.Name.StartsWith(Hooks.ShimPrefix)))).ToList();
            var changedNames = new HashSet<string>(changed.Select(m => m.FullName));
            var after = VerifyAll(patched, managed, changed.Concat(bootstrap.Methods).Concat(bootstrap.NestedTypes.SelectMany(t => t.Methods)).Distinct());
            var before = VerifyAll(clean, managed, original.GetTypes().SelectMany(t => t.Methods).Where(m => changedNames.Contains(m.FullName)));
            var remaining = before.GroupBy(e => e).ToDictionary(g => g.Key, g => g.Count());
            var added = new List<string>();
            foreach (var error in after)
            {
                if (remaining.TryGetValue(error, out int count) && count > 0) remaining[error] = count - 1;
                else added.Add(error);
            }
            foreach (var e in added) Console.WriteLine("NEW PROBLEM " + e);
            Console.WriteLine($"ilcheck: {changed.Count} changed game method(s) plus the bootstrap class; {before.Count} pre-existing finding(s) in the original, {added.Count} new");
            return added.Count == 0 ? 0 : 7;
        }
    }
}
