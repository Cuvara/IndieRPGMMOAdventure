namespace TestLab
{
    using UnityEngine;

    /// <summary>
    /// Which presentation path draws the world in this player, and how a rendered Unity position
    /// maps back to the server's wire space. Pure; covered by <c>GameObjectPresentationTests</c>.
    /// </summary>
    /// <remarks>
    /// <para><b>Modes.</b> <see cref="GameObject"/> when the scene has a
    /// <c>Cuvara.Netcode.GameObjects.NetworkWorldPresenter</c> (the Netcode GameObject path, for
    /// example <c>GameObjectTestLab.unity</c>); otherwise <see cref="Dots"/> (<c>DotsWorldBridge</c>
    /// and ECS views, for example <c>MultiplayerCombatTest.unity</c>). The value is written as
    /// <c>presentation</c> in the <c>configured</c> event and in <c>summary.json</c>.</para>
    /// <para><b>Wire space.</b> The server's frame is Z-up: X and Y are horizontal, Z is the height
    /// of the feet. Both presentation paths draw wire <c>(x, y, z)</c> at Unity
    /// <c>(x, z + pivot, y)</c>. The pivot is <c>GameObjectTransformSink.PivotHeight</c> on the
    /// GameObject path (1 by default) and 0 on the DOTS path, where <c>EntityElevationSystem</c>
    /// writes the height into <c>LocalTransform.Position.y</c> as it is.</para>
    /// </remarks>
    public static class PresentationMode
    {
        /// <summary>The Netcode GameObject path (<c>NetworkWorldPresenter</c>).</summary>
        public const string GameObject = "gameobject";

        /// <summary>The DOTS path (<c>DotsWorldBridge</c>, ECS views).</summary>
        public const string Dots = "dots";

        /// <summary>The mode for a scene where a presenter was or was not found.</summary>
        public static string Detect(bool presenterFound) => presenterFound ? GameObject : Dots;

        /// <summary>
        /// Maps a rendered Unity position back to wire space:
        /// <c>wire (x, y, z) = Unity (position.x, position.z, position.y - pivotHeight)</c>.
        /// </summary>
        public static void UnityToWire(Vector3 position, float pivotHeight, out float x, out float y, out float z)
        {
            x = position.x;
            y = position.z;
            z = position.y - pivotHeight;
        }
    }
}
