using Accessibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

public class LocalizationUtils
{
    private static Dictionary<int, LocalizationKey> ORDERS = new Dictionary<int, LocalizationKey>
    {
        [1] = LocalizationKey.FORMATTING_ORDINAL_NUMBER_1,
        [2] = LocalizationKey.FORMATTING_ORDINAL_NUMBER_2,
        [3] = LocalizationKey.FORMATTING_ORDINAL_NUMBER_3,
        [4] = LocalizationKey.FORMATTING_ORDINAL_NUMBER_4,
        [5] = LocalizationKey.FORMATTING_ORDINAL_NUMBER_5,
        [6] = LocalizationKey.FORMATTING_ORDINAL_NUMBER_6,
        [7] = LocalizationKey.FORMATTING_ORDINAL_NUMBER_7,
        [8] = LocalizationKey.FORMATTING_ORDINAL_NUMBER_8,
        [9] = LocalizationKey.FORMATTING_ORDINAL_NUMBER_9,
        [10] = LocalizationKey.FORMATTING_ORDINAL_NUMBER_10,
    };

    internal static bool HasKey(LocalizationKey key)
    {
        // Used to enable/disable narration in the tutorial
        // The narrator will only disappear if a particular key hasn't been localized
        // Note that we cannot default here
        return GameStrings.HasKey(key.Key) || DefaultGameStrings.Has(key.Key);
    }

    public static string Get(LocalizationKey key)
    {
        // macOS port: the player's own wording, if they've changed this message
        if (Accessibility.MacPhrases.TryGet(key.Key, out var custom))
        {
            return custom;
        }
        if (GameStrings.HasKey(key.Key))
        {
            return GameStrings.Get(key.Key);
        }
        else
        {
            return DefaultGameStrings.Get(key.Key);
        }
    }

    public static string Format(LocalizationKey key, params object[] args)
    {
        if (Accessibility.MacPhrases.TryFormat(key.Key, args, out var custom))
        {
            return custom;
        }
        if (GameStrings.HasKey(key.Key))
        {
            return GameStrings.Format(key.Key, args);
        }
        else
        {
            return DefaultGameStrings.Format(key.Key, args);
        }
    }

    public static string FormatPlurals(LocalizationKey key, GameStrings.PluralNumber[] pluralNumbers, params object[] args)
    {
        if (Accessibility.MacPhrases.TryFormatPlurals(key.Key, pluralNumbers, args, out var custom))
        {
            return custom;
        }
        if (GameStrings.HasKey(key.Key))
        {
            return GameStrings.FormatPlurals(key.Key, pluralNumbers, args);
        }
        else
        {
            return DefaultGameStrings.FormatPlurals(key.Key, pluralNumbers, args);
        }
    }

    public static bool HasOverrideForKey(KeyCode keyCode)
    {
        var stringsKey = GetKeyOverrideLocalizationKey(keyCode);
        return GameStrings.HasKey(stringsKey) || DefaultGameStrings.Has(stringsKey);
    }

    public static string GetOverrideForKey(KeyCode keyCode)
    {
        var stringsKey = GetKeyOverrideLocalizationKey(keyCode);

        if (GameStrings.HasKey(stringsKey))
        {
            return GameStrings.Get(stringsKey);
        }
        else
        {
            return DefaultGameStrings.Get(stringsKey);
        }
    }

    private static string GetKeyOverrideLocalizationKey(KeyCode keyCode)
    {
        var keyCodeStr = keyCode.ToString();
        return String.Format(LocalizationKey.INPUT_KEY_OVERRIDE_FORMAT, keyCodeStr);
    }

    public static string GetPeriod()
    {
        return Get(LocalizationKey.FORMATTING_PERIOD);
    }

    public static string GetSentenceEndingCharacters()
    {
        return Get(LocalizationKey.FORMATTING_SENTENCE_ENDING_CHARACTERS);
    }

    public static string GetOrdinalNumber(int num)
    {
        if (num >= 1 && num <= 10 && HasKey(ORDERS[num])) // Simply default to a normal digit representation for non-translated locales
        {
            return Get(ORDERS[num]);
        }

        return $"{num}";
    }

    public static bool IsOrdinalNumber(string text)
    {
        return GetOrdinalNumbers().Contains(text);
    }
    private static List<string> GetOrdinalNumbers()
    {
        var ret = new List<string>();

        foreach (var entry in ORDERS)
        {
            ret.Add(GetOrdinalNumber(entry.Key));
        }

        return ret;
    }
}
