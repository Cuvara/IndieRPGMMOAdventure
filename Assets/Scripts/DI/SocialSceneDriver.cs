namespace Scripts.DI
{
    using System;
    using System.Threading;
    using Cuvara.Netcode.Client;
    using Cuvara.Netcode.Social;
    using Cuvara.UIToolkit.Flow;
    using Cuvara.UIToolkit.ViewModel;
    using Cysharp.Threading.Tasks;
    using Scripts.Nakama;
    using Scripts.Nakama.Social;
    using Scripts.UI.Social;
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.UIElements;
    using VContainer;
    using VContainer.Unity;

    /// <summary>Opens social screens from keyboard input while the player is in the main scene.</summary>
    /// <remarks>The scene driver owns only its cancellation source; EconomySceneDriver owns the navigator.</remarks>
    public sealed class SocialSceneDriver : ITickable, IDisposable
    {
        private readonly NetworkClient client;
        private readonly SocialService social;
        private readonly NakamaSessionService session;
        private readonly ScreenNavigator navigator;
        private readonly Func<bool> textFieldFocused;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private bool busy;
        private bool disposed;

        /// <summary>Creates the input driver using the active navigator's UI Toolkit focus.</summary>
        [Inject]
        public SocialSceneDriver(NetworkClient client, SocialService social, NakamaSessionService session, ScreenNavigator navigator)
            : this(client, social, session, navigator, null)
        {
        }

        /// <summary>Creates the input driver with a focus seam for EditMode tests.</summary>
        public SocialSceneDriver(
            NetworkClient client,
            SocialService social,
            NakamaSessionService session,
            ScreenNavigator navigator,
            Func<bool> textFieldFocused)
        {
            this.client = client ?? throw new ArgumentNullException(nameof(client));
            this.social = social ?? throw new ArgumentNullException(nameof(social));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
            this.textFieldFocused = textFieldFocused ?? (() => IsTextFieldFocused(this.navigator.Top?.View?.Root));
        }

        /// <summary>Handles T, F, and G keyboard shortcuts when a text field is not focused.</summary>
        public void Tick()
        {
            if (this.disposed || this.busy || this.navigator.IsBusy ||
                ShouldIgnoreShortcuts(this.textFieldFocused) || Keyboard.current == null)
            {
                return;
            }

            if (Keyboard.current.tKey.wasPressedThisFrame)
            {
                this.OpenChatAsync().Forget();
            }
            else if (Keyboard.current.fKey.wasPressedThisFrame)
            {
                this.OpenSimpleAsync<FriendsViewModel>().Forget();
            }
            else if (Keyboard.current.gKey.wasPressedThisFrame)
            {
                this.OpenSimpleAsync<GuildViewModel>().Forget();
            }
        }

        /// <summary>Applies the text-focus gate used by <see cref="Tick"/>.</summary>
        public static bool ShouldIgnoreShortcuts(Func<bool> focusProbe)
        {
            return focusProbe != null && focusProbe();
        }

        /// <summary>Returns true when the given screen root contains the focused UI Toolkit text field.</summary>
        public static bool IsTextFieldFocused(VisualElement root)
        {
            // A TextField delegates focus to its inner text input, so the focused element is
            // usually a child of the field rather than the field itself.
            var focused = root?.panel?.focusController?.focusedElement as VisualElement;
            var field = focused as TextField ?? focused?.GetFirstAncestorOfType<TextField>();
            return field != null && root.Contains(field);
        }

        /// <summary>Cancels work started by this driver.</summary>
        public void Dispose()
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;
            this.lifetime.Cancel();
            this.lifetime.Dispose();
        }

        private async UniTask OpenChatAsync()
        {
            if (this.navigator.Top is SocialChatViewModel)
            {
                await this.OpenAsync<SocialChatViewModel, SocialChatModel>(null);
                return;
            }

            if (!this.social.IsConnected)
            {
                Debug.LogWarning("[Social] Cannot open chat while social services are disconnected.");
                return;
            }

            var mapId = this.client.CurrentMapId;
            if (string.IsNullOrWhiteSpace(mapId))
            {
                Debug.LogWarning("[Social] Cannot open zone chat before a map is current.");
                return;
            }

            var gameId = this.session.Session?.Vars != null &&
                this.session.Session.Vars.TryGetValue("game", out var value) ? value : null;
            if (string.IsNullOrWhiteSpace(gameId))
            {
                Debug.LogWarning("[Social] Cannot open zone chat without a session game id.");
                return;
            }

            await this.OpenAsync<SocialChatViewModel, SocialChatModel>(new SocialChatModel(gameId, mapId));
        }

        private async UniTask OpenSimpleAsync<T>() where T : BaseScreenViewModel
        {
            if (this.navigator.Top is T)
            {
                await this.OpenAsync<T>();
                return;
            }

            if (!this.social.IsConnected)
            {
                Debug.LogWarning("[Social] Cannot open a social screen while services are disconnected.");
                return;
            }

            await this.OpenAsync<T>();
        }

        private async UniTask OpenAsync<T>() where T : BaseScreenViewModel
        {
            this.busy = true;
            try
            {
                if (this.navigator.Top is T)
                {
                    await this.navigator.PopAsync();
                }
                else if (!this.disposed)
                {
                    await this.navigator.PushAsync<T>();
                }
            }
            catch (Exception exception)
            {
                if (!this.disposed)
                {
                    Debug.LogWarning("[Social] screen could not open: " + exception.Message);
                }
            }
            finally
            {
                this.busy = false;
            }
        }

        private async UniTask OpenAsync<T, TModel>(TModel model) where T : BaseScreenViewModel<TModel>
        {
            this.busy = true;
            try
            {
                if (this.navigator.Top is T)
                {
                    await this.navigator.PopAsync();
                }
                else if (!this.disposed)
                {
                    await this.navigator.PushAsync<T, TModel>(model);
                }
            }
            catch (Exception exception)
            {
                if (!this.disposed)
                {
                    Debug.LogWarning("[Social] screen could not open: " + exception.Message);
                }
            }
            finally
            {
                this.busy = false;
            }
        }
    }
}
