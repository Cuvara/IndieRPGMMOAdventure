namespace Scripts.Gameplay.Economy
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// Catalog-only JSON reader. Unlike the netcode JSON value, it exposes arbitrary locale/product
    /// map keys and keeps integers as Int64 rather than rounding wallet amounts through double.
    /// </summary>
    internal sealed class CatalogJsonReader
    {
        private readonly string json;
        private int position;

        private CatalogJsonReader(string json) { this.json = json; }

        internal static Dictionary<string, object> Read(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new FormatException("catalog JSON is empty");
            var reader = new CatalogJsonReader(json);
            var result = reader.Value(0) as Dictionary<string, object>;
            reader.Whitespace();
            if (reader.position != json.Length) throw reader.Invalid();
            return result ?? throw new FormatException("catalog must be a JSON object");
        }

        private object Value(int depth)
        {
            if (depth > 32) throw new FormatException("catalog JSON nesting exceeds 32");
            this.Whitespace();
            if (this.position >= this.json.Length) throw this.Invalid();
            switch (this.json[this.position])
            {
                case '{':
                    this.position++;
                    var members = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (this.Take('}')) return members;
                    do
                    {
                        this.Whitespace();
                        var key = this.String();
                        this.Expect(':');
                        if (members.ContainsKey(key)) throw new FormatException("duplicate JSON key: " + key);
                        members.Add(key, this.Value(depth + 1));
                    } while (this.Take(','));
                    this.Expect('}');
                    return members;
                case '[':
                    this.position++;
                    var items = new List<object>();
                    if (this.Take(']')) return items;
                    do { items.Add(this.Value(depth + 1)); } while (this.Take(','));
                    this.Expect(']');
                    return items;
                case '"': return this.String();
                case 't': this.Literal("true"); return true;
                case 'f': this.Literal("false"); return false;
                case 'n': this.Literal("null"); return null;
                default: return this.Number();
            }
        }

        private string String()
        {
            this.Expect('"');
            var result = new StringBuilder();
            while (this.position < this.json.Length)
            {
                var c = this.json[this.position++];
                if (c == '"') return result.ToString();
                if (c < ' ') throw this.Invalid();
                if (c != '\\') { result.Append(c); continue; }
                if (this.position >= this.json.Length) throw this.Invalid();
                switch (this.json[this.position++])
                {
                    case '"': result.Append('"'); break;
                    case '\\': result.Append('\\'); break;
                    case '/': result.Append('/'); break;
                    case 'b': result.Append('\b'); break;
                    case 'f': result.Append('\f'); break;
                    case 'n': result.Append('\n'); break;
                    case 'r': result.Append('\r'); break;
                    case 't': result.Append('\t'); break;
                    case 'u':
                        if (this.position + 4 > this.json.Length || !ushort.TryParse(
                            this.json.Substring(this.position, 4), NumberStyles.AllowHexSpecifier,
                            CultureInfo.InvariantCulture, out var code)) throw this.Invalid();
                        result.Append((char)code);
                        this.position += 4;
                        break;
                    default: throw this.Invalid();
                }
            }

            throw this.Invalid();
        }

        private object Number()
        {
            var start = this.position;
            if (this.At('-')) this.position++;
            if (this.At('0')) this.position++;
            else
            {
                if (!this.Digit()) throw this.Invalid();
                while (this.Digit()) this.position++;
            }

            var integer = true;
            if (this.At('.'))
            {
                integer = false;
                this.position++;
                if (!this.Digit()) throw this.Invalid();
                while (this.Digit()) this.position++;
            }

            if (this.At('e') || this.At('E'))
            {
                integer = false;
                this.position++;
                if (this.At('+') || this.At('-')) this.position++;
                if (!this.Digit()) throw this.Invalid();
                while (this.Digit()) this.position++;
            }

            var raw = this.json.Substring(start, this.position - start);
            if (integer)
            {
                if (long.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)) return value;
                throw new FormatException("catalog integer is outside Int64: " + raw);
            }

            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
                !double.IsNaN(number) && !double.IsInfinity(number)) return number;
            throw this.Invalid();
        }

        private bool Digit() => this.position < this.json.Length && this.json[this.position] >= '0' && this.json[this.position] <= '9';
        private bool At(char c) => this.position < this.json.Length && this.json[this.position] == c;

        private bool Take(char c)
        {
            this.Whitespace();
            if (!this.At(c)) return false;
            this.position++;
            return true;
        }

        private void Expect(char c) { if (!this.Take(c)) throw this.Invalid(); }
        private void Literal(string value)
        {
            for (var i = 0; i < value.Length; i++)
                if (this.position >= this.json.Length || this.json[this.position++] != value[i]) throw this.Invalid();
        }

        private void Whitespace()
        {
            while (this.position < this.json.Length)
            {
                var c = this.json[this.position];
                if (c != ' ' && c != '\t' && c != '\r' && c != '\n') break;
                this.position++;
            }
        }

        private FormatException Invalid() => new FormatException("invalid catalog JSON at offset " + this.position);
    }
}
