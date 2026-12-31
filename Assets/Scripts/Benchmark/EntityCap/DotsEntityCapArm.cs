#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC && CUVARA_DOTS
namespace Scripts.Benchmark.EntityCap
{
    using System;
    using System.Collections.Generic;
    using Cuvara.DOTS.Configuration;
    using Cuvara.DOTS.Netcode;
    using Cuvara.DOTS.Simulation;
    using Cuvara.DOTS.Views;
    using Cuvara.Netcode.View;
    using Scripts.DI.Dots;
    using Unity.Entities;
    using UnityEngine;
    using Object = UnityEngine.Object;

    /// <summary>
    /// The DOTS arm: <see cref="DotsEntityView"/> mirrors in the default ECS world, installed with
    /// <see cref="DotsNetcodeBootstrap.Install"/>, views leased from the client's
    /// <see cref="PrimitiveViewAssetProvider"/> through an <see cref="EntityViewRegistry"/>, and one
    /// <see cref="WorldViewBinder"/>(view, null, null, interpolation) ticked every frame.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The install and the frame follow <c>Scripts.DI.Dots.EcsSessionInstallation</c>: simulation
    /// systems, catalog, <see cref="TypeArchetypeResolver"/> over
    /// <see cref="DotsViewArchetypes.ServerKindMappings"/>, <see cref="DotsEntityView"/> on the XZ
    /// plane, then per frame a <see cref="SessionResetGate{T}"/> whose session start runs
    /// <c>BeginGeneration</c> then <c>binder.Reset</c>, and whose feed is
    /// <c>binder.Tick(world, userId)</c>. What the shipped installation adds on top (prediction,
    /// elevation, minimap, camera follow, projectiles) is left out: the stream carries no local
    /// player, no height and no projectiles, so those modules would have nothing to do.
    /// </para>
    /// <para>
    /// <b>The view registry is this arm's.</b> The root <c>GameLifetimeScope</c> autoruns in every
    /// scene and installs <c>DotsViewBootstrap</c> with its own provider; <see cref="Install"/>
    /// re-points that singleton at this arm's registry (the bootstrap's documented re-install), so
    /// every view here comes from the primitive provider whatever the root scope chose.
    /// </para>
    /// <para>
    /// <b>Scale.</b> The view transform sync overwrites a view's scale with the catalog's, so the
    /// catalog carries the <see cref="EntityCapPrimitives"/> scales and the drawn size matches the
    /// GameObject arm.
    /// </para>
    /// </remarks>
    public sealed class DotsEntityCapArm : IEntityCapArm
    {
        private readonly SessionResetGate<object> gate = new SessionResetGate<object>();
        private readonly List<ViewConfig> configs = new List<ViewConfig>();
        private readonly Action<object> beginSession;
        private readonly Action feed;

        private SyntheticPresentationSession session;
        private World world;
        private PrimitiveViewAssetProvider provider;
        private EntityViewRegistry registry;
        private ViewArchetypeLibrary library;
        private ViewConfigCatalog catalog;
        private DotsEntityView view;
        private WorldViewBinder binder;
        private bool installed;

        public DotsEntityCapArm()
        {
            this.beginSession = this.BeginSession;
            this.feed = this.Feed;
        }

        public EntityCapArm Arm => EntityCapArm.Dots;

        public int LiveViews => this.registry?.Count ?? 0;

        /// <summary>The adapter; null before <see cref="Install"/>.</summary>
        public DotsEntityView View => this.view;

        public bool Install(SyntheticPresentationSession syntheticSession, Transform viewRoot, int peakCount)
        {
            this.session = syntheticSession ?? throw new ArgumentNullException(nameof(syntheticSession));
            this.world = World.DefaultGameObjectInjectionWorld;
            if (this.world == null || !this.world.IsCreated)
            {
                Debug.LogError("[ENTITY-CAP] dots arm: no default ECS world.");
                return false;
            }

            this.provider = new PrimitiveViewAssetProvider(viewRoot);
            this.registry = new EntityViewRegistry(this.provider, viewRoot);
            DotsViewBootstrap.Install(this.world, this.registry);
            DotsSimulationBootstrap.InstallSimulationSystems(this.world);

            this.BuildLibrary();
            this.catalog = new ViewConfigCatalog();
            if (!this.catalog.TryBuild(this.library, out var report, this.provider.IsWarm) || report.HasErrors)
            {
                report.Log();
                Debug.LogError($"[ENTITY-CAP] dots arm: view catalog invalid ({report.ErrorCount} error(s), listed above).");
                this.DisposeCatalogAndLibrary();
                return false;
            }

            this.catalog.Install(this.world);

            var mappings = DotsViewArchetypes.ServerKindMappings;
            var rules = new TypeArchetypeResolver.Rule[mappings.Length];
            for (var i = 0; i < rules.Length; i++)
            {
                rules[i] = new TypeArchetypeResolver.Rule(mappings[i].Key, mappings[i].Value);
            }

            var resolver = new TypeArchetypeResolver(DotsViewArchetypes.PlayerLocal, null, rules);
            this.view = new DotsEntityView(this.catalog, resolver, SnapshotSpaceMapping.XZPlane);
            DotsNetcodeBootstrap.Install(this.world, this.view);
            this.binder = new WorldViewBinder(this.view, null, null, EntityCapInterpolation.Config);

            // Prewarm to the ramp's peak, as the GameObject arm does: pool growth mid-run would be
            // measured as presentation cost. Synchronous with the primitive provider.
            var perKind = Mathf.Max(1, (peakCount + 1) / 2);
            this.provider.PrewarmAsync(DotsViewArchetypes.PlayerRemote, perKind).GetAwaiter().GetResult();
            this.provider.PrewarmAsync(DotsViewArchetypes.Mob, perKind).GetAwaiter().GetResult();

            this.installed = true;
            Debug.Log($"[ENTITY-CAP] dots arm installed: prewarmed {perKind} views per kind.");
            return true;
        }

        public void Tick(float deltaSeconds)
        {
            if (!this.installed)
            {
                return;
            }

            this.gate.Tick(this.session.InWorld, this.session.Session, this.beginSession, this.feed);
        }

        public void Dispose()
        {
            if (this.installed && this.world is { IsCreated: true })
            {
                // Reverse of install, in EcsSessionInstallation's order: the adapter with its
                // mirrors, then the catalog singleton, then the provider's keys; the blob last.
                DotsNetcodeBootstrap.Uninstall(this.world, destroyMirrors: true);
                this.catalog?.Uninstall(this.world);
                if (this.catalog != null && this.provider != null)
                {
                    foreach (var key in this.catalog.ViewKeys())
                    {
                        this.provider.Release(key);
                    }
                }
            }

            this.installed = false;
            this.DisposeCatalogAndLibrary();
        }

        private void BeginSession(object _)
        {
            // EcsSessionInstallation.OnSessionBegan: generation first, so the old session's queued
            // commands are stale before the binder's next Tick; then the binder.
            this.view.BeginGeneration();
            this.binder.Reset();
        }

        private void Feed()
        {
            this.binder.Tick(this.session.World, this.session.UserId);
        }

        private void BuildLibrary()
        {
            ViewConfig Config(string key, float scale, float lift)
            {
                var config = ScriptableObject.CreateInstance<ViewConfig>();
                config.name = key;
                config.Configure(key, pool: 8, uniformScale: scale, position: new Vector3(0f, lift, 0f));
                this.configs.Add(config);
                return config;
            }

            // Every archetype the client maps, as in EcsSessionInstallation's placeholder library, so
            // the mapping table validates; only player-remote and mob are ever streamed.
            this.library = ScriptableObject.CreateInstance<ViewArchetypeLibrary>();
            this.library.name = "EntityCapViewLibrary";
            this.library.Configure(
                new ViewArchetypeLibrary.Entry { Name = DotsViewArchetypes.PlayerLocal, Config = Config(DotsViewArchetypes.PlayerLocal, 1.2f, 1f) },
                new ViewArchetypeLibrary.Entry { Name = DotsViewArchetypes.PlayerRemote, Config = Config(DotsViewArchetypes.PlayerRemote, EntityCapPrimitives.Player.Scale, 1f) },
                new ViewArchetypeLibrary.Entry { Name = DotsViewArchetypes.Mob, Config = Config(DotsViewArchetypes.Mob, EntityCapPrimitives.Mob.Scale, 0.5f) },
                new ViewArchetypeLibrary.Entry { Name = DotsViewArchetypes.Projectile, Config = Config(DotsViewArchetypes.Projectile, 0.4f, 0f) },
                new ViewArchetypeLibrary.Entry { Name = DotsViewArchetypes.Item, Config = Config(DotsViewArchetypes.Item, 0.5f, 0.25f) });
        }

        private void DisposeCatalogAndLibrary()
        {
            this.catalog?.Dispose();
            this.catalog = null;
            if (this.library != null)
            {
                Object.Destroy(this.library);
                this.library = null;
            }

            foreach (var config in this.configs)
            {
                if (config != null)
                {
                    Object.Destroy(config);
                }
            }

            this.configs.Clear();
        }
    }
}
#endif
