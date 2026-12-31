namespace TestLab.GameObjects
{
    using System;
    using Cuvara.Netcode.Client;
    using Cuvara.Netcode.GameObjects.Entities;
    using Cuvara.Netcode.GameObjects.Overlay;
    using Cuvara.Netcode.Prediction;
    using Cuvara.Netcode.Presentation;
    using Cuvara.Netcode.Protocol;
    using Cuvara.Netcode.Snapshot;
    using Cuvara.Netcode.View;
    using Scripts.Gameplay.Maps;
    using Shared.GameLogic.Components;
    using UnityEngine;

    /// <summary>
    /// The per-session half of the GameObject TestLab scene, next to the package's
    /// <c>NetworkWorldPresenter</c>: the map geometry and the projectile predictor of each new
    /// session, the snapshot hooks the binder and the projectile predictor need, and the camera
    /// target. Everything the presenter already does (session gate, input egress, binder tick,
    /// predictor reset, server protocol and tick rate) stays in the package's
    /// <see cref="WorldPresenter"/>.
    /// </summary>
    /// <remarks>
    /// <para><b>Session begin.</b> <see cref="WorldPresenter.SessionBegan"/> runs after the
    /// presenter reset the binder and the predictor and selected the server's movement model and
    /// tick rate. This handler then does what <c>EcsSessionInstallation.ApplyServerProtocol</c>
    /// does in MainScene: the map's geometry for the predictor (<see cref="MapGeometrySource"/>,
    /// flat when the map has no file) and a new <see cref="ProjectilePredictor"/> for a protocol 3
    /// server, none below it.</para>
    /// <para><b>Per frame</b> (after the presenter's <c>Update</c>): the projectile predictor
    /// advances, and the camera rig follows the local player's view, snapping when the view
    /// object changes (a first spawn, a reconnect) so the camera never sweeps across the map.</para>
    /// <para><b>Per snapshot</b> (<see cref="NetworkClient.SnapshotReceived"/>): the binder learns
    /// the explicit <c>removed</c> ids (diagnostics) and the projectile predictor applies the
    /// snapshot, which hands a predicted shot over to the server entity with its
    /// <c>spawn_seq</c>.</para>
    /// </remarks>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(ExecutionOrder)]
    public sealed class GameObjectLabSession : MonoBehaviour
    {
        /// <summary>After <c>NetworkWorldPresenter.Update</c> (default order 0), before the camera rig (100).</summary>
        public const int ExecutionOrder = 50;

        /// <summary>Prefix of every log line of the GameObject scene. Not a harness marker.</summary>
        public const string LogTag = "[GameObjectLab]";

        private NetworkClient client;
        private LocalMovePredictor predictor;
        private WorldViewBinder binder;
        private NetworkEntityRegistry registry;
        private CameraFollowRig cameraRig;
        private WorldPresenter core;
        private Transform cameraTarget;
        private Action onSessionBegan;
        private Action<ResolvedSnapshot> onSnapshot;

        /// <summary>The local projectile predictor of the current session; null before a protocol 3 session.</summary>
        public ProjectilePredictor ProjectilePredictor { get; private set; }

        /// <summary>Sessions this component has applied the server protocol for. Diagnostics.</summary>
        public int SessionsApplied { get; private set; }

        /// <summary>The presenter core this component listens to; null before <see cref="Attach"/>.</summary>
        public WorldPresenter Core => this.core;

        /// <summary>The binder the presenter feeds; null before <see cref="Initialize"/>.</summary>
        public WorldViewBinder Binder => this.binder;

        /// <summary>Hands this component the session's services. Call before <see cref="Attach"/>.</summary>
        public void Initialize(
            NetworkClient networkClient,
            LocalMovePredictor movePredictor,
            WorldViewBinder viewBinder,
            NetworkEntityRegistry entityRegistry,
            CameraFollowRig rig)
        {
            this.Detach();
            this.client = networkClient ?? throw new ArgumentNullException(nameof(networkClient));
            this.binder = viewBinder ?? throw new ArgumentNullException(nameof(viewBinder));
            this.registry = entityRegistry ?? throw new ArgumentNullException(nameof(entityRegistry));
            this.predictor = movePredictor;
            this.cameraRig = rig;
            this.onSnapshot = this.OnSnapshot;
            this.client.SnapshotReceived += this.onSnapshot;
        }

        /// <summary>Listens for the new sessions of <paramref name="presenterCore"/>.</summary>
        public void Attach(WorldPresenter presenterCore)
        {
            if (this.core != null && this.onSessionBegan != null)
            {
                this.core.SessionBegan -= this.onSessionBegan;
            }

            this.core = presenterCore ?? throw new ArgumentNullException(nameof(presenterCore));
            this.onSessionBegan = this.OnSessionBegan;
            this.core.SessionBegan += this.onSessionBegan;
        }

        private void Update()
        {
            if (this.client == null)
            {
                return;
            }

            this.ProjectilePredictor?.Advance(Time.deltaTime);
            this.FollowLocalPlayer();
        }

        private void FollowLocalPlayer()
        {
            if (this.cameraRig == null)
            {
                return;
            }

            Transform target = null;
            var userId = this.client.UserId;
            if (!string.IsNullOrEmpty(userId) &&
                this.registry.TryGet(userId, out var local) &&
                local != null &&
                local.isActiveAndEnabled)
            {
                target = local.transform;
            }

            if (ReferenceEquals(target, this.cameraTarget))
            {
                return;
            }

            // The rig snaps by itself when its target changes.
            this.cameraTarget = target;
            this.cameraRig.Target = target;
        }

        private void OnSnapshot(ResolvedSnapshot snapshot)
        {
            this.binder?.NoteRemovedIds(snapshot.Removed);
            this.ProjectilePredictor?.ApplySnapshot(snapshot);
        }

        private void OnSessionBegan()
        {
            var version = this.client.ServerProtocolVersion;
            var mapId = this.client.CurrentMapId;
            var geometry = MapGeometrySource.LoadOrNull(mapId, out var origin);

            // Null geometry restores the flat world of the predictor's own bounds, which is what
            // the server runs for a map with no file. The presenter already selected the model and
            // the tick rate, so the geometry is the last thing the predictor is given.
            this.predictor?.SetMapGeometry(geometry);

            if (WireProtocolVersion.Supports(version, WireProtocolVersion.Motor3D))
            {
                var tickRate = this.client.TickRate > 0
                    ? (int)this.client.TickRate
                    : this.predictor?.TickRateHz ?? GameConstants.DefaultTickRate;
                this.ProjectilePredictor = new ProjectilePredictor(tickRate, geometry ?? this.predictor?.Geometry);
            }
            else
            {
                this.ProjectilePredictor = null;
            }

            // The new session respawns every view: drop the old camera target so the next frame
            // snaps to the re-placed local player.
            this.cameraTarget = null;
            this.SessionsApplied++;

            Debug.Log(
                $"{LogTag} Session began ({this.SessionsApplied}): server protocol {version}, " +
                $"{(this.predictor != null && this.predictor.UsesCharacterMotor ? "3D CharacterMotor" : "planar")} prediction, " +
                $"map '{mapId}' geometry {origin}, projectile prediction {(this.ProjectilePredictor != null ? "on" : "off")}, " +
                $"reconnects handled {this.core?.ReconnectsHandled ?? 0}.");
        }

        private void Detach()
        {
            if (this.client != null && this.onSnapshot != null)
            {
                this.client.SnapshotReceived -= this.onSnapshot;
            }

            if (this.core != null && this.onSessionBegan != null)
            {
                this.core.SessionBegan -= this.onSessionBegan;
            }

            this.core = null;
            this.onSnapshot = null;
            this.onSessionBegan = null;
        }

        private void OnDestroy()
        {
            this.Detach();
            this.ProjectilePredictor = null;
            this.client = null;
        }
    }
}
