namespace TestLab.GameObjects
{
    using System;
    using Cuvara.Netcode.Client;
    using Cuvara.Netcode.Prediction;
    using Cuvara.Netcode.Presentation;
    using Cuvara.Netcode.Protocol.Messages;
    using Scripts.DI;
    using Scripts.Gameplay.Content;
    using Scripts.Gameplay.Presentation;
    using Shared.GameLogic.Components;
    using UnityEngine;

    /// <summary>
    /// Adds the cast to an outgoing input exactly as the MainScene's DOTS egress does
    /// (<c>Scripts.DI.Dots.InputEgress.TryAddProjectileCast</c>): the content's first projectile
    /// ability, aimed at the source's explicit aim point, else where the pointer meets the ground
    /// at the player's height, else <see cref="NoPointerAimDistance"/> units along wire +y; the
    /// shot is predicted on the session's <see cref="ProjectilePredictor"/> and its
    /// <c>spawn_seq</c> goes on the wire.
    /// </summary>
    /// <remarks>
    /// <para>The same rules for when nothing is sent: no content ability, no projectile predictor
    /// (a server below protocol 3), no known feet, or a refused spawn (aim on the origin). A cast
    /// the client cannot predict is not one it requests. The first refusal for a missing ability
    /// or predictor is logged once.</para>
    /// <para>The composer never touches <c>Tick</c>, <c>MoveX</c>, <c>MoveY</c> or <c>Jump</c>:
    /// the predictor records exactly what the egress sends.</para>
    /// </remarks>
    public sealed class LabCastComposer : IInputComposer
    {
        /// <summary>
        /// How far along wire +y a cast with no pointer and no explicit aim point is aimed. The same
        /// value as <c>Scripts.DI.Dots.InputEgress.NoPointerAimDistance</c>; repeated here so this
        /// assembly does not reference the DOTS integration.
        /// </summary>
        public const float NoPointerAimDistance = 10f;

        private readonly Func<ProjectilePredictor> projectiles;
        private readonly GameContentService content;
        private readonly LocalMovePredictor predictor;
        private readonly NetworkClient client;
        private readonly IGameplayInputSource input;
        private readonly Func<Camera> camera;
        private bool castWarningLogged;

        public LabCastComposer(
            Func<ProjectilePredictor> projectiles,
            GameContentService content,
            LocalMovePredictor predictor,
            NetworkClient client,
            IGameplayInputSource input,
            Func<Camera> camera)
        {
            this.projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
            this.content = content;
            this.predictor = predictor;
            this.client = client ?? throw new ArgumentNullException(nameof(client));
            this.input = input ?? throw new ArgumentNullException(nameof(input));
            this.camera = camera;
        }

        /// <summary>Casts added to an input so far. Diagnostics.</summary>
        public int CastsComposed { get; private set; }

        /// <summary>Cast presses that sent no cast (nothing valid to send). Diagnostics.</summary>
        public int CastsRefused { get; private set; }

        public void Compose(InputMessage message, bool castPressed)
        {
            if (!castPressed || message == null)
            {
                return;
            }

            var ability = this.content != null ? this.content.Catalog.FirstProjectileAbility() : null;
            var projectilePredictor = this.projectiles();
            if (ability == null || projectilePredictor == null)
            {
                this.CastsRefused++;
                if (!this.castWarningLogged)
                {
                    this.castWarningLogged = true;
                    Debug.LogWarning(
                        GameObjectLabSession.LogTag + " cast key ignored: " +
                        (projectilePredictor == null
                            ? $"the server speaks protocol {this.client.ServerProtocolVersion} (projectiles need 3)."
                            : "the content has no projectile ability (content not loaded yet?)."));
                }

                return;
            }

            if (!this.TryGetLocalFeet(out var feet))
            {
                this.CastsRefused++;
                return;
            }

            var aim = this.AimFrom(feet);
            var spawnSeq = projectilePredictor.Fire(
                AimPoint.LaunchOrigin(feet),
                AimPoint.LaunchTarget(aim),
                ability.ProjectileSpeed,
                ability.ProjectileRadius,
                ability.ProjectileRange);
            if (spawnSeq == 0u)
            {
                // ProjectileLogic refused (aim on the origin): send nothing, predict nothing.
                this.CastsRefused++;
                return;
            }

            message.AbilityId = ability.Id;
            message.AimX = aim.X;
            message.AimY = aim.Y;
            message.AimZ = aim.Z;
            message.SpawnSeq = spawnSeq;
            this.CastsComposed++;
        }

        /// <summary>The local player's feet in wire space: the predicted body, else the snapshot.</summary>
        private bool TryGetLocalFeet(out Vec3 feet)
        {
            if (this.predictor != null && this.predictor.IsEnabled && this.predictor.Reconciles > 0)
            {
                feet = this.predictor.Position3;
                return true;
            }

            if (this.client.World.TryGet(this.client.UserId, out var self))
            {
                feet = new Vec3(self.X, self.Y, self.Z);
                return true;
            }

            feet = default;
            return false;
        }

        /// <summary>The explicit aim point, else the pointer's ground point at the feet's height, else wire +y.</summary>
        private Vec3 AimFrom(in Vec3 feet)
        {
            if (this.input.TryAimPoint(new Vector3(feet.X, feet.Y, feet.Z), out var explicitAim))
            {
                return new Vec3(explicitAim.x, explicitAim.y, explicitAim.z);
            }

            var cam = this.camera?.Invoke();
            if (cam == null)
            {
                cam = Camera.main;
            }

            if (cam != null &&
                this.input.TryPointerPosition(out var screen) &&
                AimPoint.TryGroundAim(cam.ScreenPointToRay(screen), feet.Z, out var aim))
            {
                return aim;
            }

            return new Vec3(feet.X, feet.Y + NoPointerAimDistance, feet.Z);
        }
    }
}
