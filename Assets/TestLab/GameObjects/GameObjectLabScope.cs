namespace TestLab.GameObjects
{
    using Cuvara.Netcode.Client;
    using Cuvara.Netcode.GameObjects;
    using Cuvara.Netcode.GameObjects.DI;
    using Cuvara.Netcode.GameObjects.Entities;
    using Cuvara.Netcode.GameObjects.Overlay;
    using Cuvara.Netcode.GameObjects.Pooling;
    using Cuvara.Netcode.Prediction;
    using Cuvara.Netcode.Presentation;
    using Cuvara.Netcode.View;
    using Scripts.DI;
    using Scripts.Gameplay.Content;
    using UnityEngine;
    using VContainer;
    using VContainer.Unity;

    /// <summary>
    /// The scene scope of <c>Assets/Scenes/Tests/GameObjectTestLab.unity</c>: MainScene's own
    /// composition, presented through the netcode GameObject path (<c>Cuvara.Netcode.GameObjects</c>)
    /// instead of DOTS. A child of the root <c>GameLifetimeScope</c>, like <c>MainSceneScope</c>.
    /// </summary>
    /// <remarks>
    /// <para><b>The session is MainScene's.</b> <see cref="Configure"/> runs
    /// <see cref="MainSceneInstaller.Install"/>, the same registrations <c>MainSceneScope</c> makes,
    /// so <c>MainSessionDriver</c> authenticates the device with Nakama, connects through the
    /// gateway, joins the map and prints the same <c>[DOTSNet] Auth OK, user_id=</c> and
    /// <c>[DOTSNet] IN WORLD as</c> markers. The installer's <c>DotsWorldBridge</c> callback is a
    /// no-op here because the scene has no bridge, so no DOTS ingress, DOTS prediction or DOTS view
    /// feed is installed: the GameObject presenter is the only consumer of the world.</para>
    /// <para><b>The presentation.</b> <c>RegisterGameObjectWorld</c> registers the pool, registry,
    /// sink, views, event router and presentation session. The build callback then builds a
    /// <see cref="WorldViewBinder"/> over the <see cref="NetworkEntityViews"/> and the ROOT
    /// <see cref="LocalMovePredictor"/>, feeds the presenter's <see cref="NetworkInputSender"/>
    /// with a <see cref="GameplayInputAdapter"/> over the ROOT <see cref="IGameplayInputSource"/>
    /// (so a testlab run's scripted input drives it) and a <see cref="LabCastComposer"/> (MainScene's
    /// cast and aim), and initialises the presenter before the session driver connects.</para>
    /// <para>The scene objects are assigned by the Editor builder
    /// (<c>TestLab.Editor.GameObjectTestLabSceneBuilder</c>) through <see cref="SetSceneReferences"/>.
    /// A missing presenter, input sender, event router or session component is added at runtime
    /// with a warning, and a missing prefab library falls back to
    /// <see cref="PrimitiveViewPrefabs.CreateRuntimeLibrary"/>, so a half-generated scene still
    /// presents the world rather than staying silently empty.</para>
    /// </remarks>
    public sealed class GameObjectLabScope : LifetimeScope
    {
        [Header("GameObject presentation")]
        [Tooltip("Entity type -> prefab. Empty builds the primitive library in code at startup.")]
        [SerializeField] private NetworkPrefabLibrary prefabLibrary;

        [SerializeField] private NetworkWorldPresenter presenter;
        [SerializeField] private NetworkInputSender inputSender;
        [SerializeField] private NetworkGameEventRouter eventRouter;
        [SerializeField] private GameObjectLabSession session;

        [Tooltip("Camera rig that follows the local player. Empty uses Camera.main without following.")]
        [SerializeField] private CameraFollowRig cameraRig;

        [Tooltip("Parent of the live entity views. Empty puts them at the scene root.")]
        [SerializeField] private Transform worldRoot;

        private NetworkPrefabLibrary library;
        private Camera viewCamera;

        /// <summary>The presenter this scope initialises.</summary>
        public NetworkWorldPresenter Presenter => this.presenter;

        /// <summary>The per-session component next to the presenter.</summary>
        public GameObjectLabSession Session => this.session;

        /// <summary>The library the pool resolves from: the assigned asset or the runtime fallback. Null before the container is built.</summary>
        public NetworkPrefabLibrary Library => this.library;

        /// <summary>The serialized library asset the builder assigned; null means the runtime fallback.</summary>
        public NetworkPrefabLibrary AssignedLibrary => this.prefabLibrary;

        /// <summary>The serialized input sender the builder assigned.</summary>
        public NetworkInputSender InputSender => this.inputSender;

        /// <summary>The serialized event router the builder assigned.</summary>
        public NetworkGameEventRouter EventRouter => this.eventRouter;

        /// <summary>The serialized camera rig the builder assigned.</summary>
        public CameraFollowRig CameraRig => this.cameraRig;

        /// <summary>The cast composer handed to the input sender; null before the container is built.</summary>
        public LabCastComposer CastComposer { get; private set; }

        /// <summary>Editor builder entry: assigns the generated scene objects. Not for runtime use.</summary>
        public void SetSceneReferences(
            NetworkPrefabLibrary library,
            NetworkWorldPresenter worldPresenter,
            NetworkInputSender sender,
            NetworkGameEventRouter router,
            GameObjectLabSession labSession,
            CameraFollowRig rig,
            Transform viewRoot)
        {
            this.prefabLibrary = library;
            this.presenter = worldPresenter;
            this.inputSender = sender;
            this.eventRouter = router;
            this.session = labSession;
            this.cameraRig = rig;
            this.worldRoot = viewRoot;
        }

        protected override void Configure(IContainerBuilder builder)
        {
            base.Configure(builder);

            // MainScene's registrations, unchanged: the session flow and its markers come from here.
            MainSceneInstaller.Install(builder);

            this.EnsureSceneObjects();
            this.library = this.prefabLibrary != null
                ? this.prefabLibrary
                : PrimitiveViewPrefabs.CreateRuntimeLibrary(this.transform);
            this.viewCamera = this.cameraRig != null ? this.cameraRig.GetComponent<Camera>() : null;
            if (this.viewCamera == null)
            {
                this.viewCamera = Camera.main;
            }

            builder.RegisterGameObjectWorld(this.library, viewParent: this.worldRoot, camera: this.viewCamera);
            builder.RegisterBuildCallback(this.Wire);
        }

        private void Wire(IObjectResolver resolver)
        {
            var client = resolver.Resolve<NetworkClient>();
            var predictor = resolver.Resolve<LocalMovePredictor>();
            var input = resolver.Resolve<IGameplayInputSource>();
            var content = resolver.Resolve<GameContentService>();
            var views = resolver.Resolve<NetworkEntityViews>();
            var pool = resolver.Resolve<GameObjectViewPool>();
            int prewarmed = pool.Prewarm(this.library);

            // The views straight into the binder (not wrapped in TransformSinkView), with the root
            // predictor: the binder hands the local player the predicted position and reconciles.
            var binder = new WorldViewBinder(views, predictor);

            this.session.Initialize(client, predictor, binder, views.Registry, this.cameraRig);

            var cam = this.viewCamera;
            this.CastComposer = new LabCastComposer(
                () => this.session != null ? this.session.ProjectilePredictor : null,
                content,
                predictor,
                client,
                input,
                () => cam != null ? cam : Camera.main);

            // Source and composer before Initialize: the presenter binds the sender in Initialize.
            this.inputSender.Source = new GameplayInputAdapter(input);
            this.inputSender.Composer = this.CastComposer;
            this.presenter.InputSender = this.inputSender;
            this.presenter.Initialize(resolver.Resolve<IPresentationSession>(), binder, predictor);

            this.session.Attach(this.presenter.Core);
            this.eventRouter.Initialize(client, resolver.Resolve<GameEventRouter>(), this.presenter.Core);

            Debug.Log(
                $"{GameObjectLabSession.LogTag} presentation=gameobject: library '{this.library.name}' " +
                $"({this.library.Count} rows, {prewarmed} prewarmed), input egress " +
                $"{(this.inputSender.Egress != null ? "on" : "OFF")}, no DotsWorldBridge in this scene.");
        }

        /// <summary>Adds any scene component the builder did not assign, so the scene still presents.</summary>
        private void EnsureSceneObjects()
        {
            GameObject host = null;
            GameObject Host()
            {
                if (host == null)
                {
                    host = this.presenter != null ? this.presenter.gameObject : new GameObject("NetworkWorld");
                }

                return host;
            }

            if (this.presenter == null)
            {
                Debug.LogWarning($"{GameObjectLabSession.LogTag} no NetworkWorldPresenter assigned; adding one at runtime.");
                this.presenter = Host().AddComponent<NetworkWorldPresenter>();
            }

            this.inputSender = this.EnsureComponent(this.inputSender, Host);
            this.eventRouter = this.EnsureComponent(this.eventRouter, Host);
            this.session = this.EnsureComponent(this.session, Host);
        }

        private T EnsureComponent<T>(T assigned, System.Func<GameObject> host)
            where T : Component
        {
            if (assigned != null)
            {
                return assigned;
            }

            Debug.LogWarning($"{GameObjectLabSession.LogTag} no {typeof(T).Name} assigned; adding one at runtime.");
            var go = host();
            return go.TryGetComponent(out T found) ? found : go.AddComponent<T>();
        }
    }
}
