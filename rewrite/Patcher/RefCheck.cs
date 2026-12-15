using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;

namespace HearthstoneAccess.Patcher
{
    // Resolves every type and member reference of a dll against ONLY the given folders (the game's Managed folder,
    // plus the mod's folder for 0Harmony). Anything missing would be a MissingMethodException in the game.
    internal static class RefCheck
    {
        private sealed class OnlyTheseFolders : BaseAssemblyResolver
        {
            private readonly Dictionary<string, AssemblyDefinition> m_cache = new Dictionary<string, AssemblyDefinition>();
            private readonly string[] m_dirs;

            public OnlyTheseFolders(string[] dirs)
            {
                m_dirs = dirs;
                foreach (var d in GetSearchDirectories()) RemoveSearchDirectory(d);
            }

            public override AssemblyDefinition Resolve(AssemblyNameReference name)
            {
                if (m_cache.TryGetValue(name.Name, out var cached)) return cached;
                foreach (var dir in m_dirs)
                {
                    var path = Path.Combine(dir, name.Name + ".dll");
                    if (File.Exists(path))
                    {
                        var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { AssemblyResolver = this });
                        m_cache[name.Name] = asm;
                        return asm;
                    }
                }
                throw new AssemblyResolutionException(name);
            }
        }

        internal static int Run(string dll, string[] dirs)
        {
            var resolver = new OnlyTheseFolders(dirs.Concat(new[] { Path.GetDirectoryName(Path.GetFullPath(dll)) }).ToArray());
            var module = ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = resolver });
            var missing = new SortedSet<string>();
            int checkedCount = 0;
            foreach (var t in module.GetTypeReferences())
            {
                checkedCount++;
                try { if (t.Resolve() == null) missing.Add("type " + t.FullName + " (" + t.Scope.Name + ")"); }
                catch (Exception e) { missing.Add("type " + t.FullName + ": " + e.Message); }
            }
            foreach (var m in module.GetMemberReferences())
            {
                if (m.DeclaringType is ArrayType) continue; // array methods are provided by the runtime
                checkedCount++;
                try
                {
                    object resolved = m is MethodReference mr ? mr.Resolve() : m is FieldReference fr ? (object)fr.Resolve() : null;
                    if (resolved == null) missing.Add("member " + m.FullName + " (" + m.DeclaringType.Scope.Name + ")");
                }
                catch (Exception e) { missing.Add("member " + m.FullName + ": " + e.Message); }
            }
            foreach (var line in missing) Console.WriteLine("MISSING " + line);
            Console.WriteLine($"{Path.GetFileName(dll)}: {checkedCount} references checked, {missing.Count} missing");
            return missing.Count == 0 ? 0 : 5;
        }
    }
}
