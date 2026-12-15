using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Accessibility
{
    // Rewrite addition (22 November 2026): some key combinations never reach the game window on a Mac (macOS uses
    // Control+Tab to move between controls, so Unity doesn't see it as a key press). This reads the keyboard's state
    // straight from macOS once a frame so the Windows keys work too. Only while Hearthstone is the active app.
    internal static class NativeKeys
    {
        private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

        [DllImport(CoreGraphics)]
        private static extern bool CGEventSourceKeyState(int stateId, ushort key);

        private const ushort Tab = 0x30, LeftControl = 0x3B, RightControl = 0x3E;

        private static bool s_failed, s_tabWasDown, s_controlTab, s_logged;
        private static int s_frame = -1;

        // Called once a frame
        internal static void Frame()
        {
            if (s_failed || Time.frameCount == s_frame || Application.platform != RuntimePlatform.OSXPlayer)
            {
                return;
            }
            s_frame = Time.frameCount;
            s_controlTab = false;
            try
            {
                bool tab = CGEventSourceKeyState(0, Tab);
                if (tab && !s_tabWasDown && !Input.GetKeyDown(KeyCode.Tab) && Application.isFocused
                    && (CGEventSourceKeyState(0, LeftControl) || CGEventSourceKeyState(0, RightControl)))
                {
                    s_controlTab = true;
                    if (!s_logged)
                    {
                        s_logged = true;
                        HearthstoneAccess.ModLog.Info("native keys: Control+Tab read from macOS (the game didn't get it)");
                    }
                }
                s_tabWasDown = tab;
            }
            catch (Exception e)
            {
                s_failed = true;
                HearthstoneAccess.ModLog.Info("native keys: can't read the keyboard from macOS: " + e.Message);
            }
        }

        // Control+Tab pressed this frame without the game seeing it
        internal static bool ControlTabPressed => s_controlTab;
    }
}
