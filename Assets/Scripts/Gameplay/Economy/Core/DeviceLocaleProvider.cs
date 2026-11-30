namespace Scripts.Gameplay.Economy
{
    using System;
    using System.Globalization;
    using UnityEngine;

    /// <summary>Reads the device language, preserving the OS region when it matches Unity's language.</summary>
    public sealed class DeviceLocaleProvider : ILocaleProvider
    {
        public string Locale
        {
            get
            {
                var language = Application.systemLanguage;
                var prefix = LanguageCode(language);
                var culture = CultureInfo.CurrentUICulture;
                if (!string.IsNullOrEmpty(culture.Name) &&
                    (prefix.Length == 0 || string.Equals(culture.TwoLetterISOLanguageName, prefix, StringComparison.OrdinalIgnoreCase)))
                    return culture.Name.Replace('_', '-').ToLowerInvariant();
                culture = CultureInfo.CurrentCulture;
                if (!string.IsNullOrEmpty(culture.Name) &&
                    string.Equals(culture.TwoLetterISOLanguageName, prefix, StringComparison.OrdinalIgnoreCase))
                    return culture.Name.Replace('_', '-').ToLowerInvariant();
                if (language == SystemLanguage.ChineseTraditional) return "zh-tw";
                if (language == SystemLanguage.ChineseSimplified) return "zh-cn";
                return prefix.Length == 0 ? "en" : prefix;
            }
        }

        private static string LanguageCode(SystemLanguage language)
        {
            // Unity's enum is a language name, not an ISO language identifier.
            switch (language)
            {
                case SystemLanguage.Afrikaans: return "af";
                case SystemLanguage.Arabic: return "ar";
                case SystemLanguage.Basque: return "eu";
                case SystemLanguage.Belarusian: return "be";
                case SystemLanguage.Bulgarian: return "bg";
                case SystemLanguage.Catalan: return "ca";
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.ChineseTraditional: return "zh";
                case SystemLanguage.Czech: return "cs";
                case SystemLanguage.Danish: return "da";
                case SystemLanguage.Dutch: return "nl";
                case SystemLanguage.English: return "en";
                case SystemLanguage.Estonian: return "et";
                case SystemLanguage.Faroese: return "fo";
                case SystemLanguage.Finnish: return "fi";
                case SystemLanguage.French: return "fr";
                case SystemLanguage.German: return "de";
                case SystemLanguage.Greek: return "el";
                case SystemLanguage.Hebrew: return "he";
                case SystemLanguage.Hungarian: return "hu";
                case SystemLanguage.Icelandic: return "is";
                case SystemLanguage.Indonesian: return "id";
                case SystemLanguage.Italian: return "it";
                case SystemLanguage.Japanese: return "ja";
                case SystemLanguage.Korean: return "ko";
                case SystemLanguage.Latvian: return "lv";
                case SystemLanguage.Lithuanian: return "lt";
                case SystemLanguage.Norwegian: return "no";
                case SystemLanguage.Polish: return "pl";
                case SystemLanguage.Portuguese: return "pt";
                case SystemLanguage.Romanian: return "ro";
                case SystemLanguage.Russian: return "ru";
                case SystemLanguage.SerboCroatian: return "sh";
                case SystemLanguage.Slovak: return "sk";
                case SystemLanguage.Slovenian: return "sl";
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.Swedish: return "sv";
                case SystemLanguage.Thai: return "th";
                case SystemLanguage.Turkish: return "tr";
                case SystemLanguage.Ukrainian: return "uk";
                case SystemLanguage.Vietnamese: return "vi";
                default: return string.Empty;
            }
        }
    }
}
