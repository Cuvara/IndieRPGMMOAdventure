#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
namespace Scripts.Benchmark.EntityCap
{
    using System.Collections.Generic;
    using Cuvara.Netcode.GameObjects;
    using Cuvara.Netcode.GameObjects.Entities;
    using Cuvara.Netcode.GameObjects.Pooling;
    using Cuvara.Netcode.Interpolation;
    using Cuvara.Netcode.View;
    using UnityEngine;

    /// <summary>
    /// The GameObject arm: <see cref="NetworkEntityViews"/> over a <see cref="GameObjectViewPool"/>
    /// fed by a runtime <see cref="NetworkPrefabLibrary"/>, a <see cref="GameObjectTransformSink"/>,
    /// one <see cref="WorldViewBinder"/> and a <see cref="NetworkWorldPresenter"/> initialised with the
    /// synthetic session. The presenter's own <c>Update</c> drives the frame, exactly as in a scene
    /// that uses the package.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The library is built in code here rather than through the TestLab's
    /// <c>PrimitiveViewPrefabs</c>: that assembly is compiled only under <c>CUVARA_TESTLAB</c> and
    /// pulls the TestLab's DI scope, input and gameplay dependencies, none of which a measurement
    /// player should carry. The shapes come from <see cref="EntityCapPrimitives"/>, the DOTS arm's
    /// table.
    /// </para>
    /// <para>
    /// No predictor: the stream has no local player. The interpolation tuning is
    /// <see cref="EntityCapInterpolation.Config"/>, the one the DOTS arm uses too.
    /// </para>
    /// </remarks>
    public sealed class GameObjectEntityCapArm : IEntityCapArm
    {
        private readonly List<Object> owned = new List<Object>();
        private GameObjectViewPool pool;
        private NetworkEntityViews views;
        private NetworkWorldPresenter presenter;
        private TintOnFirstAcquire tint;

        public EntityCapArm Arm => EntityCapArm.GameObject;

        public int LiveViews => this.pool?.ActiveCount ?? 0;

        /// <summary>The presenter driving the frame; null before <see cref="Install"/>.</summary>
        public NetworkWorldPresenter Presenter => this.presenter;

        public bool Install(SyntheticPresentationSession session, Transform viewRoot, int peakCount)
        {
            var holder = new GameObject("EntityCapGameObjectTemplates");
            holder.SetActive(false);
            this.owned.Add(holder);

            var library = ScriptableObject.CreateInstance<NetworkPrefabLibrary>();
            library.name = "EntityCapRuntimeLibrary";
            this.owned.Add(library);

            var perKind = Mathf.Max(1, (peakCount + 1) / 2);
            var entries = new List<NetworkPrefabLibrary.Entry>(EntityCapPrimitives.Streamed.Length);
            var colours = new Dictionary<string, Color>();
            foreach (var spec in EntityCapPrimitives.Streamed)
            {
                var template = EntityCapPrimitives.CreateTemplate(spec, holder.transform);
                // The component NetworkEntityViews would otherwise add on first spawn.
                template.AddComponent<NetworkEntity>();
                entries.Add(new NetworkPrefabLibrary.Entry(spec.WireType, null, template, perKind));
                colours[spec.WireType] = spec.Colour;
            }

            library.SetEntries(entries);

            this.tint = new TintOnFirstAcquire(colours);
            this.pool = new GameObjectViewPool(library, null, maxPoolSize: perKind, lifecycle: this.tint);
            var prewarmed = this.pool.Prewarm(library);

            this.views = new NetworkEntityViews(this.pool, new NetworkEntityRegistry(), new GameObjectTransformSink(), viewRoot);
            var binder = new WorldViewBinder(this.views, null, null, EntityCapInterpolation.Config);

            var host = new GameObject("EntityCapNetworkWorldPresenter");
            this.owned.Add(host);
            this.presenter = host.AddComponent<NetworkWorldPresenter>();
            this.presenter.Initialize(session, binder);

            Debug.Log($"[ENTITY-CAP] gameobject arm installed: prewarmed {prewarmed} views ({perKind} per kind).");
            return true;
        }

        public void Tick(float deltaSeconds)
        {
            // NetworkWorldPresenter.Update drives the frame; nothing to do here.
        }

        public void Dispose()
        {
            this.views?.Dispose();
            this.views = null;
            this.pool?.Dispose();
            this.pool = null;
            for (var i = this.owned.Count - 1; i >= 0; i--)
            {
                if (this.owned[i] != null)
                {
                    Object.Destroy(this.owned[i]);
                }
            }

            this.owned.Clear();
            this.presenter = null;
        }

        /// <summary>
        /// Gives each instance its own material the first time it is acquired, as
        /// <c>PrimitiveViewAssetProvider.Create</c> does for every DOTS-arm view
        /// (<c>renderer.material.color</c>), so neither arm batches on a shared material the other lacks.
        /// </summary>
        private sealed class TintOnFirstAcquire : IGameObjectViewPoolLifecycle
        {
            private readonly Dictionary<string, Color> colours;
            private readonly HashSet<GameObject> tinted = new HashSet<GameObject>();

            public TintOnFirstAcquire(Dictionary<string, Color> colours)
            {
                this.colours = colours;
            }

            public void OnAcquired(ViewPrefabKey key, GameObject instance)
            {
                if (instance == null || !this.tinted.Add(instance))
                {
                    return;
                }

                var renderer = instance.GetComponent<Renderer>();
                if (renderer != null && this.colours.TryGetValue(key.EntityType, out var colour))
                {
                    renderer.material.color = colour;
                }
            }

            public void OnReleased(ViewPrefabKey key, GameObject instance)
            {
            }
        }
    }
}
#endif
