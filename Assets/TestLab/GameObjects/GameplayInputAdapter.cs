namespace TestLab.GameObjects
{
    using System;
    using Cuvara.Netcode.Presentation;
    using Scripts.DI;

    /// <summary>
    /// The package's <see cref="IGameplayInput"/> over the client's <see cref="IGameplayInputSource"/>.
    /// The GameObject scene hands this to <c>NetworkInputSender.Source</c>, so whatever the root
    /// <c>GameplayInputRouter</c> routes to (the devices, or the testlab's <c>ScriptedInputSource</c>
    /// while a run overrides it) drives the package's input egress.
    /// </summary>
    /// <remarks>
    /// Pure forwarding, no state: the egress latches the edge presses between sends itself, and
    /// it reads the move vector only at the send, exactly as the client's own DOTS egress does.
    /// The move vector is already in wire space on both sides (x right, y forward).
    /// </remarks>
    public sealed class GameplayInputAdapter : IGameplayInput
    {
        private readonly IGameplayInputSource source;

        public GameplayInputAdapter(IGameplayInputSource source)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
        }

        /// <summary>The client source every read goes to.</summary>
        public IGameplayInputSource Source => this.source;

        public void ReadMove(out float moveX, out float moveY) => this.source.ReadMove(out moveX, out moveY);

        public bool JumpPressed() => this.source.JumpPressed();

        public bool CastPressed() => this.source.CastPressed();
    }
}
