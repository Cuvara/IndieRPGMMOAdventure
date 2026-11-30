namespace Scripts.Gameplay.Economy
{
    using System;
    using System.Collections.Generic;
    using Shared.GameLogic.Content;

    /// <summary>Reads the snake_case economy object shared by /content and catalog_get.</summary>
    public static class EconomyCatalogParser
    {
        public static bool TryParse(string economyJson, long version, string hash, out EconomyCatalogView catalog, out string error)
        {
            catalog = null;
            error = null;
            try
            {
                var root = CatalogJsonReader.Read(economyJson);
                catalog = ParseObject(root, version, hash);
                return true;
            }
            catch (Exception exception) when (exception is FormatException || exception is ArgumentException || exception is OverflowException)
            {
                error = exception.Message;
                return false;
            }
        }

        private static EconomyCatalogView ParseObject(Dictionary<string, object> root, long version, string hash)
        {
            var schema = Text(root, "schema");
            if (schema != EconomyCatalog.SchemaV1) throw new FormatException("unsupported economy catalog schema: " + schema);
            var locale = Text(root, "default_locale");
            if (string.IsNullOrWhiteSpace(locale)) throw new FormatException("default_locale is required");

            var currencies = Map(root, "currencies", c => new CurrencyDefinition(Id(c), Localized(c, "name"),
                EnumValue<CurrencyHolder>(c, "holder"), EnumValue<CurrencyKind>(c, "kind"),
                Integer(c, "cap"), Asset(c), Flag(c, "hud_visible"), Flag(c, "deprecated"), Localized(c, "description", true)));
            var items = Map(root, "items", i => new ItemDefinition(Id(i), Localized(i, "name"),
                EnumValue<ItemSlot>(i, "slot"), EnumValue<ItemRarity>(i, "rarity"), Int32(i, "stack_max"),
                Int32(i, "attack"), Int32(i, "defense"), Int32(i, "level_requirement"), locale,
                Localized(i, "description", true), Entries(i, "sell_value"), Asset(i), Text(i, "visual_key"),
                Effect(i), Flag(i, "deprecated")));
            var vendors = Map(root, "vendors", v => new VendorDefinition(Id(v), Localized(v, "name"), Strings(v, "offer_ids")));
            var offers = Map(root, "offers", o => new OfferDefinition(Id(o), Localized(o, "name"),
                Entries(o, "cost"), Entries(o, "give"), Integer(o, "level_requirement")));
            var bundles = Map(root, "bundles", b => new BundleDefinition(Id(b), Localized(b, "name"),
                StringMap(b, "products"), Entries(b, "give")));
            // Rewards, loot and progression are server rules; only presentation data is projected here.
            return new EconomyCatalogView(new EconomyCatalog(schema, locale, currencies, items,
                vendors: vendors, offers: offers, bundles: bundles), version, hash);
        }

        /// <summary>Reads the HTTP envelope without converting nested catalog JSON through floating point.</summary>
        internal static EconomyCatalogView ParseContent(string json, string hash)
        {
            var root = CatalogJsonReader.Read(json);
            var economy = Object(Member(root, "economy"), "economy");
            // Reuse the same projection used for bare catalog objects.
            return ParseObject(economy, Integer(root, "catalog_version"), hash);
        }

        private static List<T> Map<T>(Dictionary<string, object> parent, string key, Func<Dictionary<string, object>, T> convert)
        {
            var result = new List<T>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var value in Array(parent, key))
            {
                var obj = Object(value, key);
                if (obj.ContainsKey("id") && !ids.Add(Id(obj))) throw new FormatException("duplicate " + key + " id: " + Id(obj));
                result.Add(convert(obj));
            }
            return result;
        }

        private static List<ResourceEntry> Entries(Dictionary<string, object> parent, string key) =>
            Map(parent, key, e => new ResourceEntry(Text(e, "resource_id"), Integer(e, "delta")));

        private static List<string> Strings(Dictionary<string, object> parent, string key)
        {
            var result = new List<string>();
            foreach (var value in Array(parent, key))
                result.Add(value as string ?? throw new FormatException(key + " must contain strings"));
            return result;
        }

        private static Dictionary<string, string> StringMap(Dictionary<string, object> parent, string key)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in Object(Member(parent, key), key))
                result.Add(pair.Key, pair.Value as string ?? throw new FormatException(key + " values must be strings"));
            return result;
        }

        private static LocalizedText Localized(Dictionary<string, object> parent, string key, bool optional = false)
        {
            if (optional && Member(parent, key) == null) return null;
            return new LocalizedText(StringMap(parent, key));
        }

        private static AssetRef Asset(Dictionary<string, object> parent)
        {
            var raw = Member(parent, "icon");
            if (raw == null) return null;
            var icon = Object(raw, "icon");
            return new AssetRef(Text(icon, "url"), Text(icon, "sha256"), Int32(icon, "width"), Int32(icon, "height"));
        }

        private static ItemUseEffect Effect(Dictionary<string, object> parent)
        {
            var raw = Member(parent, "use_effect");
            if (raw == null) return null;
            var effect = Object(raw, "use_effect");
            var type = Text(effect, "type") switch
            {
                "heal" => ItemUseEffectType.Heal,
                "apply_status" => ItemUseEffectType.ApplyStatus,
                "grant_changeset" => ItemUseEffectType.GrantChangeset,
                _ => throw new FormatException("unknown use_effect type"),
            };
            var parameters = Member(effect, "params") == null ? new Dictionary<string, object>(StringComparer.Ordinal) :
                new Dictionary<string, object>(Object(Member(effect, "params"), "params"), StringComparer.Ordinal);
            List<ResourceEntry> entries = null;
            if (type == ItemUseEffectType.GrantChangeset && parameters.ContainsKey("entries"))
            {
                entries = Entries(parameters, "entries");
                parameters.Remove("entries");
            }
            return new ItemUseEffect(type, parameters, entries);
        }

        private static T EnumValue<T>(Dictionary<string, object> parent, string key) where T : struct, Enum
        {
            var value = Text(parent, key);
            // Enum.TryParse alone also accepts numeric strings and comma-separated values.
            foreach (var name in Enum.GetNames(typeof(T)))
                if (string.Equals(name, value, StringComparison.OrdinalIgnoreCase)) return (T)Enum.Parse(typeof(T), name);
            throw new FormatException("unknown " + key + ": " + value);
        }

        private static string Id(Dictionary<string, object> parent)
        {
            var id = Text(parent, "id");
            if (string.IsNullOrWhiteSpace(id)) throw new FormatException("catalog entry id is required");
            return id;
        }

        private static object Member(Dictionary<string, object> parent, string key) => parent.TryGetValue(key, out var value) ? value : null;
        private static Dictionary<string, object> Object(object value, string key) =>
            value as Dictionary<string, object> ?? throw new FormatException(key + " must be an object");
        private static List<object> Array(Dictionary<string, object> parent, string key) =>
            Member(parent, key) is object value ? value as List<object> ?? throw new FormatException(key + " must be an array") : new List<object>();
        private static string Text(Dictionary<string, object> parent, string key) =>
            Member(parent, key) is object value ? value as string ?? throw new FormatException(key + " must be a string") : string.Empty;
        private static long Integer(Dictionary<string, object> parent, string key) =>
            Member(parent, key) is object value ? value is long number ? number : throw new FormatException(key + " must be an Int64") : 0;
        private static int Int32(Dictionary<string, object> parent, string key) => checked((int)Integer(parent, key));
        private static bool Flag(Dictionary<string, object> parent, string key) =>
            Member(parent, key) is object value ? value is bool flag ? flag : throw new FormatException(key + " must be a boolean") : false;
    }
}
