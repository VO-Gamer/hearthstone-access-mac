using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("HearthstoneAccessPersonal")]
[assembly: InternalsVisibleTo("HearthstoneAccessMacAddOn")]

namespace HearthstoneAccess
{
    // An optional add-on (HearthstoneAccessPersonal.dll beside this file); the package never has one. Started once the mod's own hooks are set up.
    internal static class PersonalAddOn
    {
        internal const string FileName = "HearthstoneAccessPersonal.dll";

        internal static void Load(GameObject driver)
        {
            try
            {
                var dir = Path.GetDirectoryName(typeof(PersonalAddOn).Assembly.Location);
                var path = Path.Combine(string.IsNullOrEmpty(dir) ? Paths.ModFolder : dir, FileName);
                if (!File.Exists(path))
                {
                    return;
                }
                var start = Assembly.LoadFrom(path).GetType("HearthstoneAccessPersonal.AddOn")?.GetMethod("Start", BindingFlags.Public | BindingFlags.Static);
                if (start == null)
                {
                    ModLog.Error("personal add-on: no AddOn.Start");
                    return;
                }
                start.Invoke(null, new object[] { driver });
            }
            catch (Exception e)
            {
                ModLog.Error("personal add-on failed to start: " + e);
            }
        }
    }
}
