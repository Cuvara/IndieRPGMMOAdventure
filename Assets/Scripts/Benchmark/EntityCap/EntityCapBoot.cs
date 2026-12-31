#if CUVARA_NETCODE && CUVARA_SHARED_GAMELOGIC
namespace Scripts.Benchmark.EntityCap
{
    using System;
    using Scripts.Benchmark;
    using UnityEngine;

    /// <summary>
    /// Entry point of the entity-cap boot scene: resolves the plan, builds one arm, feeds the
    /// synthetic stream into the session's world every frame, and drives the counts from the
    /// existing <see cref="BenchmarkRecorder"/>'s phases, so results come out as the recorder's
    /// usual JSON file and <c>[BENCH-RESULT]</c> line, labelled <c>entitycap-&lt;arm&gt;</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Frame order.</b> This component runs early (<see cref="DefaultExecutionOrder"/> -200):
    /// the stream's due snapshots are merged into the world first, then the DOTS arm's binder is
    /// ticked here, while the GameObject arm's <c>NetworkWorldPresenter.Update</c> runs later in
    /// the same frame. Either way a snapshot is presented in the frame it was merged.
    /// </para>
    /// <para>
    /// <b>Counts.</b> A phase start sets the stream's count to the phase's
    /// <see cref="BenchmarkPhase.EntityCount"/>; the next snapshot adds or removes entities. The
    /// recorder's settle window after each boundary excludes the spawn burst from the aggregates.
    /// </para>
    /// <para>
    /// <b>No server, no network.</b> Nothing here opens a socket or reads backend settings.
    /// </para>
    /// </remarks>
    [DefaultExecutionOrder(-200)]
    public sealed class EntityCapBoot : MonoBehaviour
    {
        public const string LogTag = "[ENTITY-CAP]";

        [SerializeField] private EntityCapBakedSettings baked = new EntityCapBakedSettings();

        private EntityCapPlan plan;
        private SyntheticPresentationSession session;
        private SyntheticEntityStream stream;
        private IEntityCapArm arm;
        private BenchmarkRecorder recorder;
        private Transform viewRoot;
        private BenchmarkConfig recorderConfig;

        /// <summary>The plan baked into the scene; the builder sets it before saving.</summary>
        public EntityCapBakedSettings Baked
        {
            get => this.baked;
            set => this.baked = value ?? new EntityCapBakedSettings();
        }

        public EntityCapPlan Plan => this.plan;

        public SyntheticEntityStream Stream => this.stream;

        public IEntityCapArm ActiveArm => this.arm;

        private void Start()
        {
            var desktop = !Application.isMobilePlatform;
            this.plan = EntityCapArgs.Resolve(Environment.GetCommandLineArgs(), this.baked, desktop);
            if (!this.plan.IsValid)
            {
                Debug.LogError($"{LogTag} FATAL invalid plan: {this.plan.Error}. No measurement runs.");
                this.QuitWithError();
                return;
            }

            Debug.Log($"{LogTag} arm={EntityCapArgs.NameOf(this.plan.Arm)} label={this.plan.Label} " +
                      $"seed={this.plan.Seed} snapshotHz={this.plan.SnapshotHz} phases={this.plan.PhasesText} " +
                      $"warmup={this.plan.WarmupSeconds}s settle={this.plan.SettleSeconds}s autoQuit={this.plan.AutoQuit} " +
                      $"maxExpectedFps={(this.plan.MaxExpectedFps > 0 ? this.plan.MaxExpectedFps.ToString() : "recorder default")} " +
                      $"platform={Application.platform}");

            if (desktop)
            {
                Uncap();
            }

            this.viewRoot = new GameObject("EntityCapViews").transform;
            this.session = new SyntheticPresentationSession(this.plan.SnapshotHz);
            this.stream = new SyntheticEntityStream(this.plan.Seed, this.plan.SnapshotHz);

            this.arm = CreateArm(this.plan.Arm);
            if (this.arm == null || !this.arm.Install(this.session, this.viewRoot, this.plan.PeakCount))
            {
                Debug.LogError($"{LogTag} FATAL arm '{EntityCapArgs.NameOf(this.plan.Arm)}' could not be installed. No measurement runs.");
                this.QuitWithError();
                return;
            }

            // Inactive first so ApplyPlan lands before OnEnable sizes the buffers (the recorder's
            // documented activation order, as BenchmarkBootstrap does it).
            var host = new GameObject("BenchmarkRecorder (entity-cap)");
            host.SetActive(false);
            this.recorder = host.AddComponent<BenchmarkRecorder>();
            if (this.plan.MaxExpectedFps > 0)
            {
                this.recorderConfig = ScriptableObject.CreateInstance<BenchmarkConfig>();
                this.recorderConfig.name = "EntityCapRecorderConfig";
                this.recorderConfig.MaxExpectedFps = this.plan.MaxExpectedFps;
                this.recorder.Config = this.recorderConfig;
            }

            this.recorder.ApplyPlan(
                this.plan.Phases,
                this.plan.WarmupSeconds,
                this.plan.SettleSeconds,
                this.plan.AutoQuit,
                rollingWindows: false,
                this.plan.Label);
            this.recorder.PhaseStarted += this.OnPhaseStarted;
            host.SetActive(true);
        }

        private void Update()
        {
            if (this.arm == null || this.stream == null)
            {
                return;
            }

            var dt = Time.unscaledDeltaTime;
            this.stream.Advance(dt, this.session.World);
            this.arm.Tick(dt);
        }

        private void OnDestroy()
        {
            if (this.recorder != null)
            {
                this.recorder.PhaseStarted -= this.OnPhaseStarted;
            }

            this.arm?.Dispose();
            this.arm = null;
            if (this.recorderConfig != null)
            {
                Destroy(this.recorderConfig);
                this.recorderConfig = null;
            }
        }

        /// <summary>
        /// Desktop only: vSync off and the frame rate uncapped, whatever QualitySettings or
        /// <c>-targetFps</c> chose, so both arms run as fast as they can and their frame times compare.
        /// Logged once. Mobile is left to the display's pacing.
        /// </summary>
        private static void Uncap()
        {
            var vSyncBefore = QualitySettings.vSyncCount;
            var targetBefore = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Debug.Log($"{LogTag} desktop uncapped: vSyncCount {vSyncBefore} -> 0, targetFrameRate {targetBefore} -> -1.");
        }

        private void OnPhaseStarted(int index, BenchmarkPhase phase)
        {
            this.stream.SetCount(phase.EntityCount);
            Debug.Log($"{LogTag} phase {index} '{phase.Label}': count={phase.EntityCount} for {phase.Seconds}s " +
                      $"(world={this.session.World.Count}, views={this.arm.LiveViews}, " +
                      $"snapshots={this.stream.SnapshotsProduced}, skipped={this.stream.SnapshotsSkipped}, " +
                      $"stale={this.session.World.StaleSnapshotsDropped})");
        }

        private static IEntityCapArm CreateArm(EntityCapArm which)
        {
            switch (which)
            {
                case EntityCapArm.GameObject:
                    return new GameObjectEntityCapArm();
                case EntityCapArm.Dots:
#if CUVARA_DOTS
                    return new DotsEntityCapArm();
#else
                    Debug.LogError($"{LogTag} the dots arm needs com.cuvara.dots, which this build does not have.");
                    return null;
#endif
                default:
                    return null;
            }
        }

        private void QuitWithError()
        {
            this.enabled = false;
            if (!Application.isEditor)
            {
                Application.Quit(2);
            }
        }
    }
}
#endif
