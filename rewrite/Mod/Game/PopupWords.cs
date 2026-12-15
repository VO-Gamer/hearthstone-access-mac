using System.Collections.Generic;
using System.Text;

namespace HearthstoneAccess.Game
{
    // The words in the game's object names that PopupContent goes by (no Unity here, so the tests can check them).
    // Object names are the developers' names for things, the same in every language the game is played in.
    internal static class PopupWords
    {
        // Words in object names (language independent: the game's developers named them), as whole words, so
        // "Background" isn't "back" and "ScrollController" isn't "roll"
        private static readonly HashSet<string> s_wayOut = new HashSet<string> { "close", "exit", "done", "okay", "ok", "dismiss", "cancel", "back", "continue", "x", "skip", "later", "no", "decline", "hide" };
        private static readonly HashSet<string> s_buying = new HashSet<string> { "buy", "purchase", "gold", "gem", "gems", "pay", "payment", "checkout", "currency", "price", "cost", "roll", "reroll", "pull", "craft", "crafting", "disenchant", "store", "shop", "bundle", "spend" };

        internal static bool LooksLikeWayOut(string objectName) => HasWord(objectName, s_wayOut);

        internal static bool LooksLikeBuying(string objectName) => HasWord(objectName, s_buying);

        // The narrower list for what the general readers never press: words for spending itself, not for going to the shop
        private static readonly HashSet<string> s_spending = new HashSet<string> { "buy", "purchase", "pay", "payment", "checkout", "price", "cost", "roll", "reroll", "pull", "craft", "crafting", "disenchant", "spend" };

        internal static bool LooksLikeSpending(string objectName) => HasWord(objectName, s_spending);

        // A price in real money on a button: a currency symbol ("$19.99", "19,99 €"), a currency's name with the amount
        // ("9,99 zł", "CHF 3.00"), or the currency's character right after the amount ("3,300원", "30元": the same characters
        // are in ordinary words). The game's own currencies (gold, Runestones, Arcane Orbs) show as icons, not letters.
        private static readonly char[] s_moneySymbols = { '$', '€', '£', '¥', '₩', '₽', '₹', '₺', '₱', '₫', '฿', '₪', '₴', '₦', '₸', '₼', '₾' };
        private static readonly char[] s_moneyAfterAmount = { '元', '円', '원' };
        private static readonly HashSet<string> s_moneyWords = new HashSet<string> { "zł", "kr", "kč", "ft", "lei", "chf", "rm", "rp", "usd", "eur", "gbp", "jpy", "krw", "rub", "brl", "mxn", "pln", "aud", "cad", "nzd", "cny", "twd", "rmb" };

        internal static bool LooksLikeMoney(string label)
        {
            if (string.IsNullOrEmpty(label))
            {
                return false;
            }
            if (label.IndexOfAny(s_moneySymbols) >= 0)
            {
                return true;
            }
            bool amount = false;
            for (int i = 0; i < label.Length; i++)
            {
                char c = label[i];
                if (char.IsDigit(c))
                {
                    amount = true;
                }
                else if (System.Array.IndexOf(s_moneyAfterAmount, c) >= 0)
                {
                    int j = i - 1;
                    while (j >= 0 && label[j] == ' ')
                    {
                        j--;
                    }
                    if (j >= 0 && char.IsDigit(label[j]))
                    {
                        return true;
                    }
                }
            }
            return amount && HasWord(label, s_moneyWords);
        }

        private static bool HasWord(string objectName, HashSet<string> words)
        {
            foreach (var word in Words(objectName))
            {
                if (words.Contains(word))
                {
                    return true;
                }
            }
            return false;
        }

        // "CloseButton" -> close, button; "XButton" -> x, button; "btn_OK (1)" -> btn, ok, 1
        internal static List<string> Words(string name)
        {
            var words = new List<string>();
            if (string.IsNullOrEmpty(name))
            {
                return words;
            }
            var sb = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (!char.IsLetterOrDigit(c))
                {
                    Flush(sb, words);
                    continue;
                }
                bool boundary = i > 0 && char.IsUpper(c) && (char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1])
                    || (char.IsUpper(name[i - 1]) && i + 1 < name.Length && char.IsLower(name[i + 1])));
                if (boundary)
                {
                    Flush(sb, words);
                }
                sb.Append(char.ToLowerInvariant(c));
            }
            Flush(sb, words);
            return words;
        }

        private static void Flush(StringBuilder sb, List<string> words)
        {
            if (sb.Length > 0)
            {
                words.Add(sb.ToString());
                sb.Length = 0;
            }
        }

        internal static bool IsGenericName(string name)
        {
            var n = (name ?? "").ToLowerInvariant();
            return n.Length == 0 || n.Contains("clickable") || n.Contains("hitbox") || n.Contains("collider") || n == "button" || n == "root";
        }

        // "CloseButton" -> "Close Button", "btn_back_arrow" -> "btn back arrow"
        internal static string Humanize(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            var sb = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '_' || c == '-' || c == '.')
                {
                    sb.Append(' ');
                    continue;
                }
                if (char.IsUpper(c) && i > 0 && char.IsLower(name[i - 1]))
                {
                    sb.Append(' ');
                }
                sb.Append(c);
            }
            var s = sb.ToString();
            int paren = s.IndexOf('(');
            if (paren > 0)
            {
                s = s.Substring(0, paren); // "Button (1)"
            }
            return s.Trim();
        }
    }
}
