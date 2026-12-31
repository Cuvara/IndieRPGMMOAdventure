namespace Scripts.Benchmark.EntityCap
{
    /// <summary>
    /// The presentation path an entity-cap run measures. Both arms consume the same
    /// <c>SyntheticEntityStream</c>; only the <c>IEntityView</c> behind the binder differs.
    /// </summary>
    public enum EntityCapArm
    {
        /// <summary>
        /// <c>Cuvara.Netcode.GameObjects</c>: <c>NetworkEntityViews</c> over a
        /// <c>GameObjectViewPool</c>, driven by <c>NetworkWorldPresenter</c>.
        /// </summary>
        GameObject = 0,

        /// <summary>
        /// <c>com.cuvara.dots</c>: <c>DotsEntityView</c> mirrors in the default ECS world, with views
        /// leased from the client's <c>PrimitiveViewAssetProvider</c>.
        /// </summary>
        Dots = 1,
    }
}
