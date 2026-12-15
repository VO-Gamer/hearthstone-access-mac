using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleRuneUtils
    {
        public static string StringifyRunePattern(RunePattern rp)
        {
            List<string> runes = new List<string>();
            if (rp.Blood > 0)
            {
                runes.Add(string.Format("{0} {1}", rp.Blood, LocalizationUtils.Get(LocalizationKey.READ_CARD_RUNE_BLOOD)));
            }
            if (rp.Frost > 0)
            {
                runes.Add(string.Format("{0} {1}", rp.Frost, LocalizationUtils.Get(LocalizationKey.READ_CARD_RUNE_FROST)));
            }
            if (rp.Unholy > 0)
            {
                runes.Add(string.Format("{0} {1}", rp.Unholy, LocalizationUtils.Get(LocalizationKey.READ_CARD_RUNE_UNHOLY)));
            }
            return AccessibleSpeechUtils.HumanizeList(runes);
        }
    }
}