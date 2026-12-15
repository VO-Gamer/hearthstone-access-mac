using System;
using System.IO;
using UnityEngine;

namespace HearthstoneAccess
{
    // Where things live. Everything the mod writes is in <Hearthstone folder>/Accessibility (outside the app bundle,
    // writable, kept across game updates). The rewrite's own files are in Accessibility/HearthstoneAccess; the old
    // mod's speech settings (macos-speech.txt and friends) are shared so the player's setup carries over.
    internal static class Paths
    {
        private static string s_root;

        // The folder holding Hearthstone.app (/Applications/Hearthstone), or Hearthstone.exe on Windows
        internal static string GameRoot
        {
            get
            {
                if (s_root != null)
                {
                    return s_root;
                }
                try
                {
                    var data = new DirectoryInfo(Application.dataPath);
                    if (Platform.OS.IsWindows)
                    {
                        // Windows: dataPath is <Hearthstone folder>\Hearthstone_Data
                        s_root = data.Parent?.FullName ?? Directory.GetCurrentDirectory();
                        return s_root;
                    }
                    var dir = data;
                    while (dir != null && !dir.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                    {
                        dir = dir.Parent;
                    }
                    s_root = dir?.Parent?.FullName ?? Directory.GetCurrentDirectory();
                }
                catch (Exception)
                {
                    s_root = Directory.GetCurrentDirectory();
                }
                return s_root;
            }
        }

        internal static string Accessibility => Path.Combine(GameRoot, "Accessibility");

        internal static string ModFolder => Path.Combine(Accessibility, "HearthstoneAccess");

        internal static string Setting(string name) => Path.Combine(Accessibility, name);

        internal static string Log => Path.Combine(ModFolder, "HearthstoneAccess.log");
    }
}
