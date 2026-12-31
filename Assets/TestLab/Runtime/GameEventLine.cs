namespace TestLab
{
    using Cuvara.Netcode.Protocol.Messages;

    /// <summary>
    /// The fields of one <c>events.ndjson</c> <c>game_event</c> line: one line per game event of
    /// every snapshot this client received (<c>NetworkClient.SnapshotReceived</c>,
    /// <c>ResolvedSnapshot.Events</c>), in both presentation modes. Pure; covered by
    /// <c>GameObjectPresentationTests</c>.
    /// </summary>
    /// <remarks>
    /// Fields, in this order: <c>tick</c> (the snapshot's server tick), <c>type</c> (the
    /// <see cref="GameEventType"/> name, for example <c>"Damage"</c>), <c>source</c> and
    /// <c>target</c> (entity id, or null when the event has none or this client could not resolve
    /// it) and <c>amount</c> (a number for the kinds that carry one, see
    /// <see cref="CarriesAmount"/>, else null).
    /// </remarks>
    public static class GameEventLine
    {
        /// <summary>The <c>event</c> value of the line.</summary>
        public const string EventName = "game_event";

        /// <summary>
        /// Whether <paramref name="type"/> carries a meaningful <c>amount</c>: damage, heal,
        /// experience, level and status stack count. Death, cast, status removal, projectile hit
        /// and unknown kinds do not.
        /// </summary>
        public static bool CarriesAmount(GameEventType type)
        {
            switch (type)
            {
                case GameEventType.Damage:
                case GameEventType.Heal:
                case GameEventType.XpGain:
                case GameEventType.LevelUp:
                case GameEventType.StatusApplied:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The line's fields, without braces, ready for the runner's event writer.</summary>
        public static string Fields(long tick, GameEventType type, string source, string target, int amount) =>
            "\"tick\":" + tick +
            ",\"type\":" + TestLabJson.Quote(type.ToString()) +
            ",\"source\":" + TestLabJson.Quote(string.IsNullOrEmpty(source) ? null : source) +
            ",\"target\":" + TestLabJson.Quote(string.IsNullOrEmpty(target) ? null : target) +
            ",\"amount\":" + (CarriesAmount(type) ? amount.ToString(System.Globalization.CultureInfo.InvariantCulture) : "null");
    }
}
