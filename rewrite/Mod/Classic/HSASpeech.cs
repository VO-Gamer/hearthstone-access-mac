using System;

namespace Accessibility
{
    public class HSASpeech
    {
        public class L10N
        {
            // Used for falling back to TTS in languages other than English while we think about this..
            private LocalizationKey m_localizationKey;
            private object[] m_args;

            public static L10N Of(LocalizationKey localizationKey, params object[] args)
            {
                return new L10N
                {
                    m_localizationKey = localizationKey,
                    m_args = args
                };
            }

            public string GetLocalizedText()
            {
                if (m_args == null || m_args.Length == 0)
                {
                    return LocalizationUtils.Get(m_localizationKey);
                }
                else
                {
                    return LocalizationUtils.Format(m_localizationKey, m_args);
                }
            }
        }

        public static string FILE_EXTENSION = ".ogg";

        public string Key { get; }

        public string Value { get; }

        public int Hash { get; }

        private L10N m_l10n;

        public HSASpeech(string key, string value, L10N l10n)
        {
            Key = key;
            Value = value;
            Hash = ComputeHashCode(value);
            m_l10n = l10n;
        }

        public HSASpeech(string key, int hash)
        {
            Key = key;
            Hash = hash;
        }

        public string GetFileName()
        {
            return $"{Key}-{Hash}{FILE_EXTENSION}";
        }

        private int ComputeHashCode(string value)
        {
            unchecked
            {
                int hash1 = 5381;
                int hash2 = hash1;

                for (int i = 0; i < value.Length && value[i] != '\0'; i += 2)
                {
                    hash1 = ((hash1 << 5) + hash1) ^ value[i];
                    if (i == value.Length - 1 || value[i + 1] == '\0')
                        break;
                    hash2 = ((hash2 << 5) + hash2) ^ value[i + 1];
                }

                return Math.Abs(hash1 + (hash2 * 1566083941));
            }
        }

        public string GetLocalizedText()
        {
            return m_l10n.GetLocalizedText();
        }
    }
}