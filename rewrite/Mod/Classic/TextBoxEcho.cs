using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

// Rewrite addition (asked for on 22 November 2026): Hearthstone's text boxes are drawn by the game, so VoiceOver can't
// see them: nothing was said while typing, deleting or moving the cursor. This watches the game's active text box each
// frame and says what changed, the way VoiceOver does in a Mac text field: the character typed or deleted, the
// character crossed with Left/Right (the word with Option), and the whole box with Up/Down or a bigger jump.
// Password boxes say "star" instead of the characters.
namespace Accessibility
{
    internal static class TextBoxEcho
    {
        private static bool s_active;
        private static string s_text = "";
        private static int s_caret;
        private static int s_reportedCaret;
        private static float s_lastMoveKey = -10f;
        private static float s_lastUpDown = -10f;

        // Looked up when said, so the player's own wording (or a translation) is used
        private static readonly Dictionary<char, Func<string>> s_names = new Dictionary<char, Func<string>>
        {
            { ' ', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_SPACE", "space") },
            { '.', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_PERIOD", "period") },
            { ',', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_COMMA", "comma") },
            { '!', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_EXCLAMATION_MARK", "exclamation mark") },
            { '?', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_QUESTION_MARK", "question mark") },
            { ':', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_COLON", "colon") },
            { ';', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_SEMICOLON", "semicolon") },
            { '\'', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_APOSTROPHE", "apostrophe") },
            { '"', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_QUOTE", "quote") },
            { '-', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_DASH", "dash") },
            { '_', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_UNDERSCORE", "underscore") },
            { '#', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_NUMBER_SIGN", "number sign") },
            { '@', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_AT", "at") },
            { '/', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_SLASH", "slash") },
            { '\\', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_BACKSLASH", "backslash") },
            { '(', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_LEFT_PAREN", "left paren") },
            { ')', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_RIGHT_PAREN", "right paren") },
            { '&', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_AND", "and") },
            { '+', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_PLUS", "plus") },
            { '=', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_EQUALS", "equals") },
            { '*', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_STAR", "star") },
            { '%', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_PERCENT", "percent") },
            { '$', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_DOLLAR", "dollar") },
            { '\n', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_NEW_LINE", "new line") },
            { '\t', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_TAB", "tab") },
        };

        internal static void Frame()
        {
            try
            {
                Update();
            }
            catch (Exception e)
            {
                s_active = false;
                HearthstoneAccess.ModLog.Info("text box echo: " + e.Message);
            }
        }

        private static void Update()
        {
            var input = UniversalInputManager.Get();
            if (input == null || !input.IsTextInputActive())
            {
                s_active = false;
                return;
            }
            string text = input.GetInputText() ?? "";
            int caret = GetCaret(input) ?? text.Length;
            if (!s_active)
            {
                s_active = true;
                s_text = text;
                s_caret = caret;
                s_reportedCaret = caret;
                return;
            }
            int reported = caret;
            if (MoveKeyDown())
            {
                s_lastMoveKey = Time.realtimeSinceStartup;
            }
            // The game's cursor position isn't reliable after typing (it often reads as an earlier place, and moves a frame
            // or more late), so a change in it only counts as a cursor move just after a key that moves the cursor
            bool moveKeyRecently = Time.realtimeSinceStartup - s_lastMoveKey < 0.5f;
            bool moved = reported != s_reportedCaret && moveKeyRecently && caret != s_caret;
            bool password = input.IsTextInputPassword();

            if (text != s_text)
            {
                int pre = 0;
                while (pre < text.Length && pre < s_text.Length && text[pre] == s_text[pre])
                {
                    pre++;
                }
                int suf = 0;
                while (suf < text.Length - pre && suf < s_text.Length - pre && text[text.Length - 1 - suf] == s_text[s_text.Length - 1 - suf])
                {
                    suf++;
                }
                string added = text.Substring(pre, text.Length - pre - suf);
                string removed = s_text.Substring(pre, s_text.Length - pre - suf);
                if (added.Length > 0)
                {
                    Say(Describe(added, password));
                }
                else if (removed.Length > 1 && text.Length == 0)
                {
                    // Cleared (a chat box empties itself after sending, and the message is already said)
                }
                else if (removed.Length > 0)
                {
                    Say(Describe(removed, password));
                }
                // The game moves its cursor a frame or more after the text changes: expect it after what was typed or
                // deleted, so that late move isn't taken for a cursor move (it read the whole box after each letter)
                caret = pre + added.Length;
            }
            else if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                Say(Whole(text, password));
                s_lastUpDown = Time.realtimeSinceStartup;
            }
            else if (moved && Time.realtimeSinceStartup - s_lastUpDown < 0.5f)
            {
                // The cursor move from Up/Down: the whole box was just said
            }
            else if (moved)
            {
                int from = Math.Min(caret, s_caret), to = Math.Max(caret, s_caret);
                from = Math.Max(0, Math.Min(from, text.Length));
                to = Math.Max(from, Math.Min(to, text.Length));
                string crossed = text.Substring(from, to - from);
                bool option = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
                if (crossed.Length == 1)
                {
                    Say(Describe(crossed, password));
                }
                else if (option && crossed.Trim().Length > 0)
                {
                    Say(password ? Describe(crossed.Trim(), true) : crossed.Trim());
                }
                else
                {
                    Say(Whole(text, password));
                }
            }
            else if (text.Length == 0 && (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Delete)))
            {
                Say(Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_BLANK", "blank"));
            }
            else if ((Input.GetKeyDown(KeyCode.LeftArrow) && s_caret == 0) || (Input.GetKeyDown(KeyCode.RightArrow) && s_caret >= text.Length))
            {
                // At the edge: say where you are, as the cursor didn't move
                Say(text.Length == 0 ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_BLANK", "blank") : (s_caret == 0 ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_START", "start of text") : Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_END", "end of text")));
            }
            if (text == s_text && !moved)
            {
                caret = s_caret; // not a cursor move: keep the place we expect
            }

            s_text = text;
            s_caret = caret;
            s_reportedCaret = reported;
        }

        private static bool MoveKeyDown()
        {
            return Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow)
                || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow)
                || Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.End)
                || Input.GetKeyDown(KeyCode.PageUp) || Input.GetKeyDown(KeyCode.PageDown);
        }

        private static string Whole(string text, bool password)
        {
            if (text.Length == 0)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_BLANK", "blank");
            }
            return password ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_PASSWORD_STARS", "{0} |4(star,stars)", text.Length) : text;
        }

        private static string Describe(string chars, bool password)
        {
            if (password)
            {
                return chars.Length == 1 ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_PASSWORD_STAR", "star") : Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_PASSWORD_STARS", "{0} |4(star,stars)", chars.Length);
            }
            if (chars.Length == 1)
            {
                char c = chars[0];
                if (s_names.TryGetValue(c, out var name))
                {
                    return name();
                }
                return char.IsUpper(c) ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_CAPITAL", "cap {0}", c) : c.ToString();
            }
            // Pasted or replaced text
            return chars;
        }

        private static void Say(string text)
        {
            AccessibilityMgr.Output(null, text, true);
        }

        private static FieldInfo s_fieldUi, s_field;
        private static PropertyInfo s_caretProp;

        // The cursor position in the game's text box (Unity's InputField.caretPosition), or null if it can't be read
        private static int? GetCaret(UniversalInputManager input)
        {
            if (s_fieldUi == null)
            {
                s_fieldUi = typeof(UniversalInputManager).GetField("m_inputFieldUI", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            var ui = s_fieldUi?.GetValue(input);
            if (ui == null)
            {
                return null;
            }
            if (s_field == null)
            {
                s_field = ui.GetType().GetField("m_inputField", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            var field = s_field?.GetValue(ui);
            if (field == null)
            {
                return null;
            }
            if (s_caretProp == null)
            {
                s_caretProp = field.GetType().GetProperty("caretPosition", BindingFlags.Instance | BindingFlags.Public);
            }
            return s_caretProp?.GetValue(field) as int?;
        }
    }
}
