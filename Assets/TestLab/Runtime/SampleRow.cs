namespace TestLab
{
    using System.Text;

    /// <summary>
    /// One entity row of a <c>samples.ndjson</c> line's <c>ents</c> array. Pure; covered by
    /// <c>GameObjectPresentationTests</c>.
    /// </summary>
    /// <remarks>
    /// <para>When this client has received the entity, the row has 9 entries:
    /// <c>[id, type, local, rx, ry, x, y, rz, z]</c>. <c>rx, ry, rz</c> are the rendered position
    /// mapped to wire space (<see cref="PresentationMode.UnityToWire"/>), <c>x, y, z</c> the newest
    /// position this client merged. When the entity is drawn but not (or no longer) in the merged
    /// world, the row has 5 entries: <c>[id, type, local, rx, ry]</c>.</para>
    /// <para><b>Backward compatible.</b> Indexes 0 to 6 mean what they meant before the Z fields
    /// were added (G11): readers that test <c>len(row) &gt;= 7</c> and read indexes 5 and 6 for the
    /// received position (rpg-factory <c>testlab/lab/analyze.py</c>) are unchanged, and the new
    /// indexes 7 and 8 are only appended.</para>
    /// </remarks>
    public static class SampleRow
    {
        /// <summary>Entries in a row for an entity this client has received.</summary>
        public const int ReceivedLength = 9;

        /// <summary>Entries in a row for an entity that is drawn but not in the merged world.</summary>
        public const int RenderedOnlyLength = 5;

        /// <summary>
        /// Appends one row to <paramref name="line"/>, preceded by a comma when
        /// <paramref name="separator"/> is true. The received values are written only when
        /// <paramref name="received"/> is true.
        /// </summary>
        public static StringBuilder Append(StringBuilder line, bool separator, string id, string type, bool local,
            float rx, float ry, float rz, bool received, float x, float y, float z)
        {
            if (separator)
            {
                line.Append(',');
            }

            line.Append('[').Append(TestLabJson.Quote(id)).Append(',').Append(TestLabJson.Quote(type))
                .Append(',').Append(local ? '1' : '0')
                .Append(',').Append(TestLabJson.Num(rx)).Append(',').Append(TestLabJson.Num(ry));
            if (received)
            {
                line.Append(',').Append(TestLabJson.Num(x)).Append(',').Append(TestLabJson.Num(y))
                    .Append(',').Append(TestLabJson.Num(rz)).Append(',').Append(TestLabJson.Num(z));
            }

            return line.Append(']');
        }
    }
}
