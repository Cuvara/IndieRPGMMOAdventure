namespace Scripts.DI
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using Scripts.Nakama.Social;
    using Scripts.UI.Party;
    using UnityEngine.InputSystem;
    using VContainer.Unity;

    /// <summary>
    /// Opens or closes the party screen on the <b>P</b> key while the player is in the main scene.
    /// </summary>
    /// <remarks>
    /// <para>The driver owns no navigation: <see cref="IPartyScreenToggle"/> pushes or pops the
    /// screen, and it already skips a press while a previous push or pop runs.</para>
    /// <para>A press is skipped while a UI Toolkit text field on the top screen has focus (the
    /// player is typing, for example a party id or a chat line) and while the navigator is busy.
    /// The text-focus check is <see cref="SocialSceneDriver"/>'s, so both drivers agree on what
    /// "typing" means.</para>
    /// <para>See docs/UI-ARCHITECTURE.md "Party screen".</para>
    /// </remarks>
    public sealed class PartySceneDriver : ITickable
    {
        private readonly IPartyScreenToggle toggle;
        private readonly IScreenNavigator navigator;
        private readonly Func<bool> textFieldFocused;
        private readonly Func<bool> togglePressed;

        /// <summary>Creates the driver over the keyboard's P key and the top screen's UI Toolkit focus.</summary>
        [VContainer.Inject]
        public PartySceneDriver(IPartyScreenToggle toggle, IScreenNavigator navigator)
            : this(toggle, navigator, null, null)
        {
        }

        /// <summary>Creates the driver with input and focus seams for EditMode tests.</summary>
        /// <param name="textFieldFocused">True while a text field has focus; null reads the top screen.</param>
        /// <param name="togglePressed">True on the frame the toggle key went down; null reads <c>Keyboard.current.pKey</c>.</param>
        public PartySceneDriver(
            IPartyScreenToggle toggle,
            IScreenNavigator navigator,
            Func<bool> textFieldFocused,
            Func<bool> togglePressed)
        {
            this.toggle = toggle ?? throw new ArgumentNullException(nameof(toggle));
            this.navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
            this.textFieldFocused = textFieldFocused
                ?? (() => SocialSceneDriver.IsTextFieldFocused(this.navigator.Top?.View?.Root));
            this.togglePressed = togglePressed ?? PartyKeyPressed;
        }

        /// <summary>Calls <see cref="IPartyScreenToggle.Toggle"/> on a P press, unless typing or navigating.</summary>
        public void Tick()
        {
            if (this.navigator.IsBusy || SocialSceneDriver.ShouldIgnoreShortcuts(this.textFieldFocused))
            {
                return;
            }

            if (this.togglePressed())
            {
                this.toggle.Toggle();
            }
        }

        private static bool PartyKeyPressed()
        {
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.pKey.wasPressedThisFrame;
        }
    }

    /// <summary>
    /// The party screen's <see cref="IPartyClient"/> over the scene's <see cref="PartyService"/>:
    /// maps <see cref="PartyInfo"/> to <see cref="PartySnapshot"/> and the service's failures to
    /// <see cref="PartyClientException"/>.
    /// </summary>
    /// <remarks>
    /// <para>The UI assembly cannot see the Nakama assembly, so this adapter lives in the DI layer.
    /// It is stateless: <see cref="Current"/>, <see cref="UserId"/> and <see cref="Changed"/> are
    /// the service's own, so a party the session flow created (<c>-cuvara-party</c>) is the party
    /// the screen shows.</para>
    /// <para>Failure mapping: <see cref="PartyException"/> (the server answered and refused)
    /// becomes <c>PartyClientException(refused: true)</c> carrying the service's diagnostic as
    /// its message and <see cref="PartyException.ServerMessage"/> as its
    /// <see cref="PartyClientException.ServerMessage"/>;
    /// <see cref="InvalidOperationException"/> (no session, or the call never got an answer)
    /// becomes <c>PartyClientException(refused: false)</c>. A cancellation passes through
    /// unchanged, and any other exception passes through too (the screen treats it as
    /// unreachable).</para>
    /// </remarks>
    public sealed class NakamaPartyClient : IPartyClient
    {
        private readonly PartyService service;

        public NakamaPartyClient(PartyService service)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <inheritdoc />
        public string UserId => this.service.UserId;

        /// <inheritdoc />
        public PartySnapshot? Current
        {
            get
            {
                var current = this.service.Current;
                return current.HasValue ? ToSnapshot(current.Value) : (PartySnapshot?)null;
            }
        }

        /// <inheritdoc />
        public event Action Changed
        {
            add => this.service.Changed += value;
            remove => this.service.Changed -= value;
        }

        /// <inheritdoc />
        public async UniTask<PartySnapshot> CreateAsync(CancellationToken cancellationToken)
        {
            try
            {
                return ToSnapshot(await this.service.CreateAsync(cancellationToken));
            }
            catch (PartyException refusal)
            {
                throw Refused(refusal);
            }
            catch (InvalidOperationException unreachable)
            {
                throw Unreachable(unreachable);
            }
        }

        /// <inheritdoc />
        public async UniTask<PartySnapshot> JoinAsync(string partyId, CancellationToken cancellationToken)
        {
            try
            {
                return ToSnapshot(await this.service.JoinAsync(partyId, cancellationToken));
            }
            catch (PartyException refusal)
            {
                throw Refused(refusal);
            }
            catch (InvalidOperationException unreachable)
            {
                throw Unreachable(unreachable);
            }
        }

        /// <inheritdoc />
        public async UniTask<PartySnapshot> GetAsync(string partyId, CancellationToken cancellationToken)
        {
            try
            {
                return ToSnapshot(await this.service.GetAsync(partyId, cancellationToken));
            }
            catch (PartyException refusal)
            {
                throw Refused(refusal);
            }
            catch (InvalidOperationException unreachable)
            {
                throw Unreachable(unreachable);
            }
        }

        /// <inheritdoc />
        public async UniTask LeaveAsync(CancellationToken cancellationToken)
        {
            try
            {
                await this.service.LeaveAsync(cancellationToken);
            }
            catch (PartyException refusal)
            {
                throw Refused(refusal);
            }
            catch (InvalidOperationException unreachable)
            {
                throw Unreachable(unreachable);
            }
        }

        /// <summary>Copies a service answer into the screen's snapshot type, members in server order.</summary>
        internal static PartySnapshot ToSnapshot(PartyInfo info)
        {
            var members = new List<string>(info.Members.Count);
            for (var i = 0; i < info.Members.Count; i++)
            {
                members.Add(info.Members[i]);
            }

            return new PartySnapshot(info.PartyId, info.LeaderId, members);
        }

        private static PartyClientException Refused(PartyException refusal) =>
            new PartyClientException(refusal.Message, refused: true, refusal.ServerMessage, refusal);

        private static PartyClientException Unreachable(InvalidOperationException unreachable) =>
            new PartyClientException(unreachable.Message, refused: false, unreachable);
    }
}
