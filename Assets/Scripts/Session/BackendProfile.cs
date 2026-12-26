namespace Scripts.Session
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using UnityEngine;

    /// <summary>Optional build-generated backend defaults. Secrets are supplied only at build or runtime.</summary>
    [Serializable]
    public sealed class BackendProfile
    {
        public const string ResourceName = "cuvara-backend-profile";
        public string profileName, gatewayHost;
        public int gatewayPort;
        public string nakamaScheme, nakamaHost;
        public int nakamaPort;
        public string nakamaServerKey, mapId, statusUrl;
        public bool gatewayTls;
        public string gatewayTlsCertFile, nakamaTlsCertFile;
        public string gatewayTlsPinPem, nakamaTlsPinPem;
        public bool @sealed;
        public string transportKey;

        public static bool TryParse(string json, out BackendProfile profile, out string error)
        {
            profile = null;
            error = null;
            if (string.IsNullOrWhiteSpace(json)) { error = "empty"; return false; }
            try
            {
                // Validate the entire object: JsonUtility accepts some malformed/trailing input.
                ReadFlatObject(json, null);
                var parsed = JsonUtility.FromJson<BackendProfile>(json);
                if (parsed == null) throw new FormatException("Expected a profile object");
                if (parsed.gatewayPort < 0 || parsed.gatewayPort > 65535)
                    throw new FormatException("gatewayPort must be in 0..65535");
                if (parsed.nakamaPort < 0 || parsed.nakamaPort > 65535)
                    throw new FormatException("nakamaPort must be in 0..65535");
                if (!string.IsNullOrEmpty(parsed.nakamaScheme) && parsed.nakamaScheme != "http" && parsed.nakamaScheme != "https")
                    throw new FormatException("nakamaScheme must be empty, http or https");
                profile = parsed;
                return true;
            }
            catch (Exception exception)
            {
                // Do not echo the JSON: it can contain build-time secrets.
                error = exception is FormatException ? exception.Message : "Invalid profile JSON (" + exception.GetType().Name + ")";
                return false;
            }
        }

        public string Lookup(string cuvaraName, string certDirectory)
        {
            switch (cuvaraName)
            {
                case "CUVARA_GATEWAY_HOST": return Value(gatewayHost);
                case "CUVARA_GATEWAY_PORT": return Port(gatewayPort);
                case "CUVARA_NAKAMA_SCHEME": return Value(nakamaScheme);
                case "CUVARA_NAKAMA_HOST": return Value(nakamaHost);
                case "CUVARA_NAKAMA_PORT": return Port(nakamaPort);
                case "CUVARA_NAKAMA_SERVER_KEY": return Value(nakamaServerKey);
                case "CUVARA_MAP_ID": return Value(mapId);
                case "CUVARA_STATUS_URL": return Value(statusUrl);
                case "CUVARA_GATEWAY_TLS": return gatewayTls ? "1" : null;
                case "CUVARA_GATEWAY_TLS_CERT": return Certificate(gatewayTlsCertFile, certDirectory);
                case "CUVARA_NAKAMA_TLS_CERT": return Certificate(nakamaTlsCertFile, certDirectory);
                case "CUVARA_GATEWAY_TLS_PIN_PEM": return Value(gatewayTlsPinPem);
                case "CUVARA_NAKAMA_TLS_PIN_PEM": return Value(nakamaTlsPinPem);
                case "CUVARA_SEALED": return @sealed ? "1" : null;
                case "CUVARA_TRANSPORT_KEY": return Value(transportKey);
                default: return null;
            }
        }

        private static string Value(string value) => string.IsNullOrEmpty(value) ? null : value;
        private static string Port(int port) => port == 0 ? null : port.ToString(CultureInfo.InvariantCulture);
        private static string Certificate(string file, string directory) => string.IsNullOrEmpty(file) ? null :
            Path.IsPathRooted(file) ? file : Path.Combine(directory ?? string.Empty, file);

        /// <summary>Reads string members of a named top-level object, validating and skipping other JSON values.</summary>
        /// <remarks>Non-string members inside the selected object are ignored; an absent object returns null.</remarks>
        public static IReadOnlyDictionary<string, string> ReadFlatObject(string json, string objectKey)
        {
            return new ObjectReader(json).Read(objectKey);
        }

        // Small strict JSON reader with bounded recursion, independent of editor-only JSON packages.
        private sealed class ObjectReader
        {
            private readonly string json;
            private int position;
            public ObjectReader(string json) { this.json = json ?? throw new FormatException("Expected a JSON object"); }
            private FormatException Invalid() => new FormatException("Invalid JSON at offset " + position);
            private void Space()
            {
                while (position < json.Length && (json[position] == ' ' || json[position] == '\t' || json[position] == '\r' || json[position] == '\n')) position++;
            }
            private bool Take(char value)
            {
                Space();
                if (position >= json.Length || json[position] != value) return false;
                position++;
                return true;
            }
            private void Need(char value) { if (!Take(value)) throw Invalid(); }
            public IReadOnlyDictionary<string, string> Read(string key)
            {
                Dictionary<string, string> result = null;
                Need('{');
                if (!Take('}'))
                {
                    do
                    {
                        string member = String();
                        Need(':');
                        if (key != null && member == key)
                        {
                            Space();
                            if (position < json.Length && json[position] == '{') result = Flat();
                            else throw new FormatException("Selected JSON member must be an object");
                        }
                        else Skip(0);
                    } while (Take(','));
                    Need('}');
                }
                Space();
                if (position != json.Length) throw Invalid();
                return result;
            }
            private Dictionary<string, string> Flat()
            {
                var values = new Dictionary<string, string>(StringComparer.Ordinal);
                Need('{');
                if (Take('}')) return values;
                do
                {
                    string name = String();
                    Need(':');
                    Space();
                    if (position < json.Length && json[position] == '"') values[name] = String();
                    else Skip(0);
                } while (Take(','));
                Need('}');
                return values;
            }
            private string String()
            {
                Need('"');
                var value = new StringBuilder();
                while (position < json.Length)
                {
                    char c = json[position++];
                    if (c == '"') return value.ToString();
                    if (c < 32) throw Invalid();
                    if (c != '\\') { value.Append(c); continue; }
                    if (position >= json.Length) throw Invalid();
                    switch (json[position++])
                    {
                        case '"': value.Append('"'); break;
                        case '\\': value.Append('\\'); break;
                        case '/': value.Append('/'); break;
                        case 'b': value.Append('\b'); break;
                        case 'f': value.Append('\f'); break;
                        case 'n': value.Append('\n'); break;
                        case 'r': value.Append('\r'); break;
                        case 't': value.Append('\t'); break;
                        case 'u':
                            if (position + 4 > json.Length || !ushort.TryParse(json.Substring(position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort code)) throw Invalid();
                            value.Append((char)code);
                            position += 4;
                            break;
                        default: throw Invalid();
                    }
                }
                throw Invalid();
            }
            private void Skip(int depth)
            {
                if (depth > 64) throw new FormatException("JSON nesting exceeds 64 levels");
                Space();
                if (position >= json.Length) throw Invalid();
                if (json[position] == '"') { String(); return; }
                if (Take('{'))
                {
                    if (Take('}')) return;
                    do { String(); Need(':'); Skip(depth + 1); } while (Take(','));
                    Need('}');
                    return;
                }
                if (Take('['))
                {
                    if (Take(']')) return;
                    do { Skip(depth + 1); } while (Take(','));
                    Need(']');
                    return;
                }
                foreach (string literal in new[] { "true", "false", "null" })
                {
                    if (position + literal.Length <= json.Length && string.CompareOrdinal(json, position, literal, 0, literal.Length) == 0)
                    { position += literal.Length; return; }
                }
                // JSON number grammar (no leading zero, mandatory fraction/exponent digits).
                if (json[position] == '-') position++;
                if (position >= json.Length) throw Invalid();
                if (json[position] == '0') position++;
                else Digits();
                if (position < json.Length && json[position] == '.') { position++; Digits(); }
                if (position < json.Length && (json[position] == 'e' || json[position] == 'E'))
                {
                    position++;
                    if (position < json.Length && (json[position] == '+' || json[position] == '-')) position++;
                    Digits();
                }
            }
            private void Digits()
            {
                int start = position;
                while (position < json.Length && json[position] >= '0' && json[position] <= '9') position++;
                if (position == start) throw Invalid();
            }
        }
    }
}
