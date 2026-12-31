namespace TestLab
{
    using System;
    using Cuvara.Netcode.GameObjects;
    using Cuvara.Netcode.GameObjects.Entities;
    using Cuvara.Netcode.Prediction;
    using Cuvara.Netcode.View;
    using UnityEngine;
    using VContainer.Unity;

    /// <summary>
    /// Reads the Netcode GameObject path (assembly <c>Cuvara.Netcode.GameObjects</c>) for the
    /// runner: whether the scene has a <see cref="NetworkWorldPresenter"/>, the presenter's binder
    /// clock, and the rendered transform of each entity view. Test-only, read-only.
    /// </summary>
    /// <remarks>
    /// <para><b>No dependency on the scene's own code.</b> Everything is found through the scene
    /// and VContainer by package type: the presenter with <c>FindAnyObjectByType</c>, the
    /// <see cref="NetworkEntityRegistry"/> and <see cref="GameObjectTransformSink"/> from whichever
    /// <see cref="LifetimeScope"/> resolves them (the scene scope that called
    /// <c>RegisterGameObjectWorld</c>; both are singletons, so the runner sees the instances the
    /// views use). <c>NDC.TestLab</c> never references the scene scope's assembly.</para>
    /// <para><b>Clock without a frame of latency.</b> <c>NetworkWorldPresenter.Update</c> ticks the
    /// binder and the transform sink writes every position synchronously in that call. The runner
    /// reads in <c>LateUpdate</c>, after it, so the binder's <c>RenderTick</c> read there is the
    /// clock of the positions drawn in the same frame. (The DOTS path is one frame behind, see
    /// <see cref="BinderProbe"/>.)</para>
    /// </remarks>
    internal sealed class GameObjectPresentationProbe
    {
        private NetworkWorldPresenter presenter;
        private NetworkEntityRegistry registry;
        private GameObjectTransformSink sink;
        private double nextPresenterLookup;
        private double nextViewsLookup;
        private bool hasRead;

        /// <summary>Latest reason the binder clock was unavailable before the first successful read.</summary>
        public string RenderClockUnavailable { get; private set; }

        /// <summary>Height from a view's pivot to its feet: the sink's, else the package default.</summary>
        public float PivotHeight => this.sink != null ? this.sink.PivotHeight : GameObjectEntityView.PivotHeight;

        /// <summary>The presenter binder's clock steering, or null while there is none.</summary>
        public PredictionClockSteering ClockSteering => this.Binder?.ClockSteering;

        private WorldViewBinder Binder => this.presenter != null ? this.presenter.Core?.Binder : null;

        /// <summary>
        /// True once a presenter has been found. Looks at most once a second until then; the first
        /// call looks at once.
        /// </summary>
        public bool Detect(double now)
        {
            if (this.presenter != null)
            {
                return true;
            }

            if (now < this.nextPresenterLookup)
            {
                return false;
            }

            this.nextPresenterLookup = now + 1.0;
            this.presenter = UnityEngine.Object.FindAnyObjectByType<NetworkWorldPresenter>(FindObjectsInactive.Include);
            return this.presenter != null;
        }

        /// <summary>The binder's render clock and newest fed server tick, read now.</summary>
        public bool TryReadClock(out double renderTick, out long lastServerTick)
        {
            renderTick = double.NaN;
            lastServerTick = -1;
            var binder = this.Binder;
            if (binder == null)
            {
                if (!this.hasRead)
                {
                    this.RenderClockUnavailable = this.presenter == null
                        ? "NetworkWorldPresenter not found in scene"
                        : "NetworkWorldPresenter not initialised (no Core)";
                }

                return false;
            }

            renderTick = binder.RenderTick;
            lastServerTick = binder.LastServerTick;
            this.hasRead = true;
            this.RenderClockUnavailable = null;
            return true;
        }

        /// <summary>
        /// True once the entity registry was resolved from a scope. Looks at most once a second
        /// until then.
        /// </summary>
        public bool TryResolveViews(double now)
        {
            if (this.registry != null)
            {
                return true;
            }

            if (now < this.nextViewsLookup)
            {
                return false;
            }

            this.nextViewsLookup = now + 1.0;
            foreach (var scope in UnityEngine.Object.FindObjectsByType<LifetimeScope>())
            {
                var container = scope != null ? scope.Container : null;
                if (container == null)
                {
                    continue;
                }

                try
                {
                    if (container.TryResolve(typeof(NetworkEntityRegistry), out object found) &&
                        found is NetworkEntityRegistry resolved)
                    {
                        this.registry = resolved;
                        this.sink = container.TryResolve(typeof(GameObjectTransformSink), out object s)
                            ? s as GameObjectTransformSink
                            : null;
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    // A scope whose registration cannot be built is not the one to read; try the next.
                    Debug.LogWarning("[TestLab] GameObject views not readable from " + scope.name + ": " + ex.Message);
                }
            }

            return false;
        }

        /// <summary>The live view of <paramref name="id"/> and its rendered Unity position.</summary>
        public bool TryGetRendered(string id, out NetworkEntity view, out Vector3 position)
        {
            position = default;
            if (this.registry == null || !this.registry.TryGet(id, out view) || !view.IsSpawned)
            {
                view = null;
                return false;
            }

            position = view.transform.position;
            return true;
        }
    }
}
