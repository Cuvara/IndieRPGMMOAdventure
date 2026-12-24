namespace TestLab
{
    using System;
    using System.Reflection;
    using Cuvara.UIToolkit.Flow;
    using Cysharp.Threading.Tasks;
    using Scripts.DI;
    using UnityEngine;
    using VContainer;
    using VContainer.Unity;

    /// <summary>
    /// The game side of <see cref="ScreenCaptureSequence"/>: pushes and pops the main scene's
    /// <see cref="IScreenNavigator"/> screens by the asset key they were registered with
    /// (<c>RegisterScreen&lt;TPresenter, TView&gt;(key)</c>). Resolves the navigator lazily from
    /// <see cref="MainSceneScope"/>, the same way the runner resolves its network services.
    /// </summary>
    /// <remarks>
    /// The navigator pushes by presenter type, so a key is first mapped to its presenter through
    /// <see cref="ScreenRegistry"/> and the generic <c>PushAsync&lt;T&gt;()</c> is closed over it by
    /// reflection. That needs the closed generic to exist at run time: fine on the Mono player
    /// the testlab builds, not guaranteed under IL2CPP stripping. A screen that needs a model is
    /// opened without one (its default), which is what a capture of the empty layout wants. A key
    /// may carry a string model (<c>Shop=vendor_01</c>): then the screen is pushed through
    /// <c>PushAsync&lt;TPresenter, string&gt;(model)</c>, which needs the presenter to implement
    /// <c>IUIToolkitScreenPresenter&lt;string&gt;</c>; a screen that takes another model type is reported, not guessed at.
    /// </remarks>
    internal sealed class NavigatorScreenCaptureHost : IScreenCaptureHost
    {
        private static readonly MethodInfo PushOfMethod =
            typeof(NavigatorScreenCaptureHost).GetMethod(nameof(PushOf), BindingFlags.NonPublic | BindingFlags.Static);

        private static readonly MethodInfo PushWithModelOfMethod =
            typeof(NavigatorScreenCaptureHost).GetMethod(nameof(PushWithModelOf), BindingFlags.NonPublic | BindingFlags.Static);

        private readonly Action<string> warn;
        private IScreenNavigator navigator;
        private ScreenRegistry registry;
        private bool inFlight;
        private UniTask operation;
        private bool resolveWarned;

        public NavigatorScreenCaptureHost(Action<string> warn)
        {
            this.warn = warn;
        }

        /// <summary>True once the navigator and the screen registry are resolved; tries to resolve each call until then.</summary>
        public bool TryResolve()
        {
            if (this.navigator != null && this.registry != null)
            {
                return true;
            }

            var scope = UnityEngine.Object.FindAnyObjectByType<MainSceneScope>();
            if (scope == null || scope.Container == null)
            {
                return false;
            }

            try
            {
                this.navigator = scope.Container.Resolve(typeof(IScreenNavigator)) as IScreenNavigator;
                this.registry = scope.Container.Resolve(typeof(ScreenRegistry)) as ScreenRegistry;
            }
            catch (VContainerException ex)
            {
                if (!this.resolveWarned)
                {
                    this.resolveWarned = true;
                    this.warn("screen navigator not resolvable yet: " + ex.Message);
                }

                this.navigator = null;
                this.registry = null;
            }

            return this.navigator != null && this.registry != null;
        }

        public bool TryPush(string key, string model, out string error)
        {
            error = null;
            if (!this.TryResolve())
            {
                error = "screen navigator is not available (MainSceneScope not resolved)";
                return false;
            }

            Type presenter = null;
            string known = string.Empty;
            foreach (Type type in this.registry.PresenterTypes)
            {
                if (!this.registry.TryGet(type, out var registration))
                {
                    continue;
                }

                known += (known.Length == 0 ? string.Empty : ", ") + registration.AssetKey;
                if (string.Equals(registration.AssetKey, key, StringComparison.Ordinal))
                {
                    presenter = type;
                }
            }

            if (presenter == null)
            {
                error = $"no registered screen with key '{key}' (registered: {(known.Length == 0 ? "none" : known)})";
                return false;
            }

            if (model != null && !ScreenModelCheck.TryAcceptString(presenter, key, out error))
            {
                return false;
            }

            try
            {
                this.operation = model == null
                    ? (UniTask)PushOfMethod.MakeGenericMethod(presenter).Invoke(null, new object[] { this.navigator })
                    : (UniTask)PushWithModelOfMethod.MakeGenericMethod(presenter).Invoke(null, new object[] { this.navigator, model });
            }
            catch (TargetInvocationException ex)
            {
                error = (ex.InnerException ?? ex).Message;
                return false;
            }
            catch (ArgumentException ex)
            {
                error = "cannot close PushAsync over " + presenter.Name + ": " + ex.Message;
                return false;
            }

            this.inFlight = true;
            return true;
        }

        public ScreenOpStatus Poll(out string error)
        {
            error = null;
            if (!this.inFlight)
            {
                return ScreenOpStatus.Done;
            }

            if (this.operation.Status == UniTaskStatus.Pending)
            {
                return ScreenOpStatus.Pending;
            }

            this.inFlight = false;
            try
            {
                this.operation.GetAwaiter().GetResult();
                return ScreenOpStatus.Done;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                return ScreenOpStatus.Failed;
            }
        }

        public void Capture(string label)
        {
            this.onCapture?.Invoke(label);
        }

        public bool TryPop(out string error)
        {
            error = null;
            if (!this.TryResolve())
            {
                error = "screen navigator is not available (MainSceneScope not resolved)";
                return false;
            }

            if (this.navigator.Depth == 0)
            {
                error = "nothing to pop: the screen stack is empty";
                return false;
            }

            this.operation = this.navigator.PopAsync();
            this.inFlight = true;
            return true;
        }

        /// <summary>Set by the runner: takes the screenshot through <c>TestLabRunner.Screenshot</c>.</summary>
        internal Action<string> onCapture;

        private static async UniTask PushOf<TPresenter>(IScreenNavigator navigator)
            where TPresenter : class, IUIToolkitScreenPresenter
        {
            await navigator.PushAsync<TPresenter>();
        }

        private static async UniTask PushWithModelOf<TPresenter>(IScreenNavigator navigator, string model)
            where TPresenter : class, IUIToolkitScreenPresenter<string>
        {
            await navigator.PushAsync<TPresenter, string>(model);
        }
    }
}
