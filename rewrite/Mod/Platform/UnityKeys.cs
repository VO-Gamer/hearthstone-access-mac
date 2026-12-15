using System.Collections.Generic;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess.Platform
{
    // Physical keys (Unity's legacy Input, as the old mod read them) to platform-neutral KeyPress values.
    internal static class UnityKeys
    {
        private static readonly KeyValuePair<KeyCode, string>[] s_keys = Build();

        private static KeyValuePair<KeyCode, string>[] Build()
        {
            var list = new List<KeyValuePair<KeyCode, string>>
            {
                new KeyValuePair<KeyCode, string>(KeyCode.UpArrow, "Up"),
                new KeyValuePair<KeyCode, string>(KeyCode.DownArrow, "Down"),
                new KeyValuePair<KeyCode, string>(KeyCode.LeftArrow, "Left"),
                new KeyValuePair<KeyCode, string>(KeyCode.RightArrow, "Right"),
                new KeyValuePair<KeyCode, string>(KeyCode.Home, "Home"),
                new KeyValuePair<KeyCode, string>(KeyCode.End, "End"),
                new KeyValuePair<KeyCode, string>(KeyCode.PageUp, "PageUp"),
                new KeyValuePair<KeyCode, string>(KeyCode.PageDown, "PageDown"),
                new KeyValuePair<KeyCode, string>(KeyCode.Return, "Enter"),
                new KeyValuePair<KeyCode, string>(KeyCode.KeypadEnter, "Enter"),
                new KeyValuePair<KeyCode, string>(KeyCode.Space, "Space"),
                new KeyValuePair<KeyCode, string>(KeyCode.Backspace, "Backspace"),
                new KeyValuePair<KeyCode, string>(KeyCode.Tab, "Tab"),
                new KeyValuePair<KeyCode, string>(KeyCode.Escape, "Escape"),
                new KeyValuePair<KeyCode, string>(KeyCode.Delete, "Delete"),
                new KeyValuePair<KeyCode, string>(KeyCode.Semicolon, "Semicolon"),
                new KeyValuePair<KeyCode, string>(KeyCode.LeftBracket, "LeftBracket"),
                new KeyValuePair<KeyCode, string>(KeyCode.RightBracket, "RightBracket"),
            };
            for (int i = 0; i < 15; i++)
            {
                list.Add(new KeyValuePair<KeyCode, string>(KeyCode.F1 + i, "F" + (i + 1)));
            }
            for (int i = 0; i < 26; i++)
            {
                list.Add(new KeyValuePair<KeyCode, string>(KeyCode.A + i, ((char)('A' + i)).ToString()));
            }
            for (int i = 0; i < 10; i++)
            {
                list.Add(new KeyValuePair<KeyCode, string>(KeyCode.Alpha0 + i, i.ToString()));
            }
            return list.ToArray();
        }

        // Keys pressed this frame. VoiceOver's own commands (Control+Option) never reach the game window as plain
        // keys, but if both are held we leave the key alone anyway.
        internal static void Collect(List<KeyPress> into)
        {
            into.Clear();
            if (!Input.anyKeyDown)
            {
                return;
            }
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool option = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool command = Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
            if (control && option)
            {
                return;
            }
            foreach (var pair in s_keys)
            {
                if (Input.GetKeyDown(pair.Key))
                {
                    into.Add(new KeyPress(pair.Value, shift, control, option, command));
                }
            }
        }
    }
}
