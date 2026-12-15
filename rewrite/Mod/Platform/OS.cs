using UnityEngine;

namespace HearthstoneAccess.Platform
{
    // Which system the game is running on. One mod DLL serves both: the Mac code (VoiceOver, AppKit, posix_spawn)
    // and the Windows code (Tolk) are each only called on their own system.
    internal static class OS
    {
        private static int s_windows = -1;

        internal static bool IsWindows
        {
            get
            {
                if (s_windows < 0)
                {
                    var platform = Application.platform;
                    s_windows = platform == RuntimePlatform.WindowsPlayer || platform == RuntimePlatform.WindowsEditor ? 1 : 0;
                }
                return s_windows == 1;
            }
        }
    }
}
