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
    using VContainer.Unity;

    /// <summary>Opens social screens from keyboard input while the player is in the main scene.</summary>
    /// <remarks>The scene driver owns only its cancellation source; EconomySceneDriver owns the navigator.</remarks>
    public sealed class SocialSceneDriver : ITickable, IDisposable
    {
        private readonly NetworkClient client;
        private readonly SocialService social;
        private readonly NakamaSessionService session;
        private readonly ScreenNavigator navigator;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private bool busy;
        private bool disposed;

        /// <summary>Creates the input driver.</summary>
        public SocialSceneDriver(NetworkClient client, SocialService social, NakamaSessionService session, ScreenNavigator navigator)
        {
            this.client = client ?? throw new ArgumentNullException(nameof(client));
            this.social = social ?? throw new ArgumentNullException(nameof(social));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
        }

        /// <summary>Handles C, F, and G keyboard shortcuts.</summary>
        public void Tick()
        {
            if (this.disposed || this.busy || this.navigator.IsBusy || Keyboard.current == null)
            {
                return;
            }

            if (Keyboard.current.cKey.wasPressedThisFrame)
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

            var gameId = this.session.Session?.Variables != null &&
                this.session.Session.Variables.TryGetValue("game", out var value) ? value : null;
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
