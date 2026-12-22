namespace TestLab
{
    using System;
    using System.Reflection;
    using Cuvara.Netcode.View;
    using UnityEngine;

    /// <summary>
    /// Reads the <see cref="WorldViewBinder"/> that draws remote entities in the shipping client:
    /// its render clock (<see cref="WorldViewBinder.RenderTick"/>) and the last server tick it fed.
    /// Test-only; reflection, so no production type grows an accessor for the testlab. The bridge
    /// lives in the <c>NDC.Scripts.Integration.Dots</c> assembly; only its private binder field is
    /// reflected.
    /// </summary>
    /// <remarks>
    /// <para><b>Why the binder and not the ECS timeline.</b> <c>DotsWorldBridge</c> feeds
    /// <c>DotsEntityView</c> untimed <c>SetState</c> commands (tick 0). The drain therefore never
    /// calls <c>InterpolationClock.NoteSnapshot</c>, the ECS <c>InterpolationTimeline</c> clock
    /// never gets a sample, and remote positions are the binder's managed interpolation. The binder's
    /// clock is the one remote entities are drawn at; the ECS clock is a fallback for a consumer of
    /// the timed path (<c>SetStateAtTick</c>).</para>
    /// <para><b>One frame of latency, by construction.</b> The binder ticks in
    /// <c>DotsWorldBridge.Update</c> and enqueues the states; <c>NetworkViewCommandSystem</c> drains
    /// them in <c>InitializationSystemGroup</c>, at the start of the NEXT frame. So the positions
    /// drawn in frame N were evaluated at the binder's <c>RenderTick</c> as it stood after frame
    /// N-1's <c>Update</c>. The runner captures it in <c>LateUpdate</c> and attributes it to the
    /// following frame.</para>
    /// <para>If the bridge or its private binder cannot be read, <see cref="RenderClockUnavailable"/>
    /// records the reason until the first successful read. The probe emits one
    /// <c>[TestLab] render clock unavailable</c> warning when the field is missing, or after a
    /// bridge has held a null binder for ten seconds. The runner writes the same reason as the
    /// <c>render_clock_unavailable</c> key in <c>summary.json</c>.</para>
    /// </remarks>
    public sealed class BinderProbe
    {
        private Type bridgeType;
        private FieldInfo binderField;
        private UnityEngine.Object bridge;
        private double nextLookup;
        private double bridgeFoundAt = double.NaN;
        private bool warningLogged;
        private bool hasRead;

        /// <summary>The bridge type used by this probe, resolved from the compiled client assembly.</summary>
        public static Type BridgeType => typeof(Scripts.DI.Dots.DotsWorldBridge);

        /// <summary>Finds the bridge's private instance field that stores its live binder.</summary>
        public static FieldInfo FindBinderField(Type bridgeType)
        {
            if (bridgeType == null)
            {
                return null;
            }

            foreach (var field in bridgeType.GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
            {
                if (field.FieldType == typeof(WorldViewBinder))
                {
                    return field;
                }
            }

            return null;
        }

        /// <summary>Latest reason the render clock was unavailable before the first successful read.</summary>
        public string RenderClockUnavailable { get; private set; }

        public bool TryRead(double now, out double renderTick, out long lastServerTick)
        {
            renderTick = double.NaN;
            lastServerTick = -1;
            var binder = this.Resolve(now);
            if (binder == null)
            {
                return false;
            }

            renderTick = binder.RenderTick;
            lastServerTick = binder.LastServerTick;
            this.hasRead = true;
            this.RenderClockUnavailable = null;
            return true;
        }

        private WorldViewBinder Resolve(double now)
        {
            // A missing field is permanent: never reach the scene lookup or GetValue with it.
            if (this.bridgeType != null && this.binderField == null)
            {
                this.SetUnavailable("DotsWorldBridge has no WorldViewBinder field", true);
                return null;
            }

            if (this.bridge == null)
            {
                // A scene without the bridge, or one not installed yet: look again once a second.
                if (now < this.nextLookup)
                {
                    return null;
                }

                this.nextLookup = now + 1.0;
                if (this.bridgeType == null)
                {
                    this.bridgeType = BridgeType;
                    this.binderField = FindBinderField(this.bridgeType);

                    if (this.binderField == null)
                    {
                        this.SetUnavailable("DotsWorldBridge has no WorldViewBinder field", true);
                        return null;
                    }
                }

                this.bridge = UnityEngine.Object.FindAnyObjectByType(this.bridgeType);
                if (this.bridge == null)
                {
                    this.SetUnavailable("DotsWorldBridge not found in scene", false);
                    return null;
                }

                this.bridgeFoundAt = now;
            }

            var binder = this.binderField.GetValue(this.bridge) as WorldViewBinder;
            if (binder == null)
            {
                this.SetUnavailable("DotsWorldBridge WorldViewBinder is null",
                    !double.IsNaN(this.bridgeFoundAt) && now >= this.bridgeFoundAt + 10.0);
            }

            return binder;
        }

        private void SetUnavailable(string reason, bool warn)
        {
            if (!this.hasRead)
            {
                this.RenderClockUnavailable = reason;
            }

            if (warn && !this.warningLogged)
            {
                this.warningLogged = true;
                Debug.LogWarning("[TestLab] render clock unavailable: " + reason);
            }
        }
    }
}
