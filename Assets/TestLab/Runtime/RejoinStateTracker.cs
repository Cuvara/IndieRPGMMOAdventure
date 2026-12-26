namespace TestLab
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using Cuvara.Netcode.Snapshot;
    using Cuvara.Netcode.World;
    using Shared.GameLogic.Components;

    /// <summary>
    /// The state behind the two churn events <c>pre_drop_state</c> and <c>rejoin_state</c>
    /// (docs/TESTLAB.md, "Rejoin events"): what this client's own entity looked like right before
    /// a session ended, and what it looked like in the first snapshot of the next session.
    /// </summary>
    /// <remarks>
    /// <para>Pure and clock-free: every wall time is passed in, so the runner wires it and the
    /// EditMode tests drive it. Both methods return the event's field list (everything after the
    /// <c>"event"</c> key, no braces) or null when there is nothing to write; the runner passes it
    /// to its <c>Event(kind, fields)</c> helper.</para>
    /// <para><b>Rejoin.</b> <see cref="ArmRejoin"/> on every transition into <c>InWorld</c>;
    /// the next <see cref="OnSnapshot"/> returns the <c>rejoin_state</c> fields and disarms.</para>
    /// <para><b>Pre-drop.</b> Every snapshot refreshes one observation of the own entity, read
    /// from the merged world so a delta that omits an unchanged own entity still counts.
    /// <see cref="TakePreDrop"/> reports it at most once per session and ends the session's
    /// observing: snapshots are ignored until the next <see cref="ArmRejoin"/>, which is also the only thing
    /// that starts a session, so a state change while the client is still connecting reports nothing. A link the client
    /// cannot see coming (a firewall cut) is therefore reported retroactively, from the last state
    /// observed before the link went silent.</para>
    /// </remarks>
    public sealed class RejoinStateTracker
    {
        /// <summary>The <c>trigger</c> of a <c>pre_drop_state</c> written by the <c>reconnect</c> plan action.</summary>
        public const string TriggerReconnectAction = "reconnect_action";

        /// <summary>The <c>trigger</c> of a <c>pre_drop_state</c> written by the <c>quit</c> plan action.</summary>
        public const string TriggerQuit = "quit";

        /// <summary>The <c>trigger</c> of a <c>pre_drop_state</c> written when the session ended without a plan action.</summary>
        public const string TriggerSessionLost = "session_lost";

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private bool armed;
        private bool sessionActive;
        private bool hasObservation;
        private bool reconnectPending;
        private long observedUnixMs;
        private long observedTick;
        private string observedEntityId;
        private float observedX;
        private float observedY;
        private int observedHp;

        /// <summary>True between <see cref="ArmRejoin"/> and the snapshot that emits <c>rejoin_state</c>.</summary>
        public bool Armed => this.armed;

        /// <summary>
        /// True from <see cref="ArmRejoin"/> until <see cref="TakePreDrop"/>: the client is in the
        /// world and this session's <c>pre_drop_state</c> is still owed.
        /// </summary>
        public bool SessionActive => this.sessionActive;

        /// <summary>True when the session has an own-entity observation to report.</summary>
        public bool HasObservation => this.hasObservation;

        /// <summary>A new session is in the world: expect one <c>rejoin_state</c> and one <c>pre_drop_state</c>.</summary>
        public void ArmRejoin()
        {
            this.armed = true;
            this.sessionActive = true;
            this.reconnectPending = false;
        }

        /// <summary>Marks a reconnect attempt so synchronous close callbacks report its trigger.</summary>
        public void BeginReconnectAction()
        {
            this.reconnectPending = this.sessionActive;
        }

        /// <summary>
        /// Completes the attempt after DropLink returns. A failed drop leaves the session observing;
        /// a successful one reports it unless a synchronous close callback already did so.
        /// </summary>
        public string CompleteReconnectAction(bool dropped, string userId)
        {
            try
            {
                return dropped && this.reconnectPending
                    ? this.TakePreDrop(TriggerReconnectAction, userId)
                    : null;
            }
            finally
            {
                this.reconnectPending = false;
            }
        }

        /// <summary>
        /// Feeds one snapshot, called after it was merged into <paramref name="world"/>. Returns the
        /// <c>rejoin_state</c> fields when this is the first snapshot since <see cref="ArmRejoin"/>.
        /// </summary>
        public string OnSnapshot(WorldState world, in ResolvedSnapshot snapshot, string userId, int generation, long nowUnixMs)
        {
            if (!this.sessionActive)
            {
                // Not in the world: a snapshot in flight during the join, or a straggler after the
                // session ended, must not seed an observation or a rejoin_state.
                return null;
            }

            var merged = default(EntitySnapshotData);
            bool hasMergedOwn = !string.IsNullOrEmpty(userId) && world != null && world.TryGet(userId, out merged);
            if (hasMergedOwn)
            {
                this.hasObservation = true;
                this.observedUnixMs = nowUnixMs;
                this.observedTick = snapshot.Tick;
                this.observedEntityId = merged.Id;
                this.observedX = merged.X;
                this.observedY = merged.Y;
                this.observedHp = merged.Hp;
            }

            if (!this.armed)
            {
                return null;
            }

            this.armed = false;
            var own = default(ResolvedEntity);
            bool present = false;
            var entities = snapshot.Entities;
            if (entities != null && !string.IsNullOrEmpty(userId))
            {
                for (int i = 0; i < entities.Count; i++)
                {
                    if (entities[i].Id == userId)
                    {
                        own = entities[i];
                        present = true;
                        break;
                    }
                }
            }

            // Snapshot membership defines presence, but only the merged world has complete
            // values when the snapshot carries a nonzero ChangedFields mask.
            bool hasState = present && hasMergedOwn;
            var b = new StringBuilder(192);
            b.Append("\"unix_ms\":").Append(nowUnixMs.ToString(Inv))
                .Append(",\"user_id\":").Append(Quote(userId))
                .Append(",\"entity_id\":").Append(Quote(present ? own.Id : userId))
                .Append(",\"present\":").Append(present ? "true" : "false")
                .Append(",\"keyframe\":").Append(snapshot.Full ? "true" : "false")
                .Append(",\"tick\":").Append(snapshot.Tick.ToString(Inv))
                .Append(",\"x\":").Append(hasState ? Num(merged.X) : "null")
                .Append(",\"y\":").Append(hasState ? Num(merged.Y) : "null")
                .Append(",\"hp\":").Append(hasState ? merged.Hp.ToString(Inv) : "null")
                .Append(",\"generation\":").Append(generation.ToString(Inv));
            return b.ToString();
        }

        /// <summary>
        /// The <c>pre_drop_state</c> fields for the session that is ending, or null when there is
        /// none to report: this session's was already taken, or the client never reached the world
        /// (a state change while still connecting is not a drop). With no observation the event still comes: tick -1 and null
        /// for the wall time and the state.
        /// </summary>
        public string TakePreDrop(string trigger, string userId)
        {
            if (!this.sessionActive)
            {
                return null;
            }

            this.sessionActive = false;
            this.armed = false;
            if (this.reconnectPending)
            {
                trigger = TriggerReconnectAction;
            }

            var b = new StringBuilder(192);
            bool seen = this.hasObservation;
            b.Append("\"unix_ms\":").Append(seen ? this.observedUnixMs.ToString(Inv) : "null")
                .Append(",\"user_id\":").Append(Quote(userId))
                .Append(",\"entity_id\":").Append(Quote(seen ? this.observedEntityId : userId))
                .Append(",\"tick\":").Append(seen ? this.observedTick.ToString(Inv) : "-1")
                .Append(",\"x\":").Append(seen ? Num(this.observedX) : "null")
                .Append(",\"y\":").Append(seen ? Num(this.observedY) : "null")
                .Append(",\"hp\":").Append(seen ? this.observedHp.ToString(Inv) : "null")
                .Append(",\"trigger\":").Append(Quote(trigger));
            this.hasObservation = false;
            return b.ToString();
        }

        private static string Num(float v) =>
            float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("R", Inv);

        private static string Quote(string s)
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
