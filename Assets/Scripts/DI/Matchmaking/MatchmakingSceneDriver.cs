namespace Scripts.DI.Matchmaking
{
    using System;
    using Cuvara.UIToolkit.Flow;
    using Scripts.UI.Social.Matchmaking;
    using UnityEngine.InputSystem;
    using VContainer.Unity;

    /// <summary>
    /// Opens or closes the matchmaking screen on the <b>M</b> key while the player is in the main scene.
    /// </summary>
    /// <remarks>
    /// <para>The driver owns no navigation: <see cref="IMatchmakingScreenToggle"/> pushes or pops the
    /// screen, and it already skips a press while a previous push or pop runs.</para>
    /// <para>A press is skipped while a UI Toolkit text field on the top screen has focus (the player is
    /// typing, for example the content id) and while the navigator is busy. The text-focus check is
    /// <see cref="SocialSceneDriver"/>'s, so every shortcut driver agrees on what "typing" means.</para>
    /// <para>See docs/UI-ARCHITECTURE.md "Matchmaking screen".</para>
    /// </remarks>
    public sealed class MatchmakingSceneDriver : ITickable
    {
        private readonly IMatchmakingScreenToggle toggle;
        private readonly IScreenNavigator navigator;
        private readonly Func<bool> textFieldFocused;
        private readonly Func<bool> togglePressed;

        /// <summary>Creates the driver over the keyboard's M key and the top screen's UI Toolkit focus.</summary>
        [VContainer.Inject]
        public MatchmakingSceneDriver(IMatchmakingScreenToggle toggle, IScreenNavigator navigator)
            : this(toggle, navigator, null, null)
        {
        }

        /// <summary>Creates the driver with input and focus seams for EditMode tests.</summary>
        /// <param name="textFieldFocused">True while a text field has focus; null reads the top screen.</param>
        /// <param name="togglePressed">True on the frame the toggle key went down; null reads <c>Keyboard.current.mKey</c>.</param>
        public MatchmakingSceneDriver(
            IMatchmakingScreenToggle toggle,
            IScreenNavigator navigator,
            Func<bool> textFieldFocused,
            Func<bool> togglePressed)
        {
            this.toggle = toggle ?? throw new ArgumentNullException(nameof(toggle));
            this.navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
            this.textFieldFocused = textFieldFocused
                ?? (() => SocialSceneDriver.IsTextFieldFocused(this.navigator.Top?.View?.Root));
            this.togglePressed = togglePressed ?? MatchmakingKeyPressed;
        }

        /// <summary>Calls <see cref="IMatchmakingScreenToggle.Toggle"/> on an M press, unless typing or navigating.</summary>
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

        private static bool MatchmakingKeyPressed()
        {
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.mKey.wasPressedThisFrame;
        }
    }
}
