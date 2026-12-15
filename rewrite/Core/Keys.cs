using System;

namespace HearthstoneAccess.Core
{
    // A key press in platform-neutral form. The platform maps physical keys (Unity KeyCode on the Mac) to these
    // names: "Up", "Down", "Left", "Right", "Home", "End", "PageUp", "PageDown", "Enter", "Space", "Backspace",
    // "Tab", "Escape", "Delete", "F1".."F15", "A".."Z", "0".."9", "Semicolon", "LeftBracket", "RightBracket".
    public struct KeyPress
    {
        public string Code;
        public bool Shift;
        public bool Control;
        public bool Option;
        public bool Command;

        public KeyPress(string code, bool shift = false, bool control = false, bool option = false, bool command = false)
        {
            Code = code;
            Shift = shift;
            Control = control;
            Option = option;
            Command = command;
        }

        public bool Is(string code) => Code == code && !Shift && !Control && !Option && !Command;
        public bool IsShift(string code) => Code == code && Shift && !Control && !Option && !Command;
        public bool IsControl(string code) => Code == code && Control && !Shift && !Option && !Command;
        public bool IsOption(string code) => Code == code && Option && !Shift && !Control && !Command;

        public bool NoModifiers => !Shift && !Control && !Option && !Command;

        public override string ToString()
        {
            return (Control ? "Control+" : "") + (Option ? "Option+" : "") + (Shift ? "Shift+" : "") + (Command ? "Command+" : "") + Code;
        }

        public static KeyPress Parse(string text)
        {
            var key = new KeyPress();
            foreach (var part in text.Split('+'))
            {
                switch (part)
                {
                    case "Shift": key.Shift = true; break;
                    case "Control": case "Ctrl": key.Control = true; break;
                    case "Option": case "Alt": key.Option = true; break;
                    case "Command": case "Cmd": key.Command = true; break;
                    default: key.Code = part; break;
                }
            }
            return key;
        }
    }

    // Mac names for keys in help text ("Return" is what the Mac keyboard says, but the old mod said Enter; keep Enter).
    public static class KeyNames
    {
        public static string Speak(string combo)
        {
            return combo.Replace("Control+", "Control ").Replace("Option+", "Option ").Replace("Shift+", "Shift ")
                .Replace("Command+", "Command ");
        }
    }
}
