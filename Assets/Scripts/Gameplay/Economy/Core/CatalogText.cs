namespace Scripts.Gameplay.Economy
{
    using System;
    using Shared.GameLogic.Content;

    public static class CatalogText
    {
        public static string Resolve(LocalizedText text, string locale, string defaultLocale)
        {
            if (text == null) return string.Empty;
            locale = Normalize(locale);
            var value = Find(text, locale);
            if (value != null) return value;
            var separator = locale.IndexOf('-');
            if (separator > 0)
            {
                value = Find(text, locale.Substring(0, separator));
                if (value != null) return value;
            }

            value = Find(text, Normalize(defaultLocale));
            if (value != null) return value;
            foreach (var pair in text.Values)
                if (!string.IsNullOrWhiteSpace(pair.Value)) return pair.Value;
            return string.Empty;
        }

        private static string Find(LocalizedText text, string locale)
        {
            foreach (var pair in text.Values)
                if (string.Equals(Normalize(pair.Key), locale, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(pair.Value))
                    return pair.Value;
            return null;
        }

        private static string Normalize(string locale) => (locale ?? string.Empty).Trim().Replace('_', '-').ToLowerInvariant();
    }
}
