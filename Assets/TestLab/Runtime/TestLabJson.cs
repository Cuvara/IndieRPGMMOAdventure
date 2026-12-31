namespace TestLab
{
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// The JSON value writers every testlab output line uses: numbers in invariant culture with a
    /// round-trip format, NaN and infinity as <c>null</c>, and minimal string escaping. Pure, so
    /// the line builders that use it (<see cref="SampleRow"/>, <see cref="GameEventLine"/>) are
    /// EditMode-testable without a player.
    /// </summary>
    public static class TestLabJson
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>A double as a JSON number; NaN and infinity as <c>null</c>.</summary>
        public static string Num(double v) =>
            double.IsNaN(v) || double.IsInfinity(v) ? "null" : v.ToString("R", Inv);

        /// <summary>A float as a JSON number; NaN and infinity as <c>null</c>.</summary>
        public static string Num(float v) =>
            float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("R", Inv);

        /// <summary>A bool as a JSON literal.</summary>
        public static string Bool(bool v) => v ? "true" : "false";

        /// <summary>A string as a quoted JSON string; null as <c>null</c>.</summary>
        public static string Quote(string s)
        {
            if (s == null)
            {
                return "null";
            }

            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", Inv));
                        }
                        else
                        {
                            sb.Append(c);
                        }

                        break;
                }
            }

            return sb.Append('"').ToString();
        }
    }
}
