namespace Scripts.UI.Hud.SafeArea
{
    using Cuvara.UIToolkit.Utilities;
    using UnityEngine;

    /// <summary>Screen pixels; stable insets are ordered left, top, right, bottom.</summary>
    public readonly struct SafeAreaSample
    {
        public readonly Rect SafeRect;
        public readonly Vector2 ScreenSize;
        public readonly Vector4 StableInsets;

        public SafeAreaSample(Rect safeRect, Vector2 screenSize, Vector4 stableInsets = default)
        {
            this.SafeRect = safeRect;
            this.ScreenSize = screenSize;
            this.StableInsets = stableInsets;
        }

        public Vector4 CalculatePadding(float pixelsPerPoint)
        {
            var screen = SafeAreaCalculator.CalculatePadding(this.SafeRect, this.ScreenSize, pixelsPerPoint);
            var stableRect = Rect.MinMaxRect(this.StableInsets.x, this.StableInsets.w,
                this.ScreenSize.x - this.StableInsets.z, this.ScreenSize.y - this.StableInsets.y);
            var stable = SafeAreaCalculator.CalculatePadding(stableRect, this.ScreenSize, pixelsPerPoint);
            return new Vector4(Mathf.Max(screen.x, stable.x), Mathf.Max(screen.y, stable.y),
                Mathf.Max(screen.z, stable.z), Mathf.Max(screen.w, stable.w));
        }
    }

    public interface ISafeAreaSource
    {
        SafeAreaSample Read();
    }

    /// <summary>Shared across documents; JNI is cached and never runs each frame.</summary>
    public sealed class ScreenSafeAreaSource : ISafeAreaSource
    {
        public static readonly ScreenSafeAreaSource Instance = new ScreenSafeAreaSource();

#if UNITY_ANDROID && !UNITY_EDITOR
        private Vector2 cachedSize;
        private Rect cachedSafeRect;
        private ScreenOrientation cachedOrientation;
        private Vector4 cachedInsets;
        private float nextRead;
#endif

        public SafeAreaSample Read()
        {
            var size = new Vector2(Screen.width, Screen.height);
            var safeRect = Screen.safeArea;
            var stable = Vector4.zero;
#if UNITY_ANDROID && !UNITY_EDITOR
            // Stable insets do not depend on bar visibility. Also retry once a second for
            // navigation-mode/configuration changes that leave the screen dimensions alone.
            if (size != this.cachedSize || safeRect != this.cachedSafeRect ||
                Screen.orientation != this.cachedOrientation || Time.realtimeSinceStartup >= this.nextRead)
            {
                this.cachedSize = size;
                this.cachedSafeRect = safeRect;
                this.cachedOrientation = Screen.orientation;
                this.nextRead = Time.realtimeSinceStartup + 1f;
                this.cachedInsets = ReadAndroidInsets();
            }
            stable = this.cachedInsets;
#endif
            return new SafeAreaSample(safeRect, size, stable);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static Vector4 ReadAndroidInsets()
        {
            // Some OEMs return null before the window attaches; every JNI operation,
            // including disposal, stays inside this fallback boundary.
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    if (version.GetStatic<int>("SDK_INT") < 30) return Vector4.zero;
                }
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
                using (var windowInsets = decor.Call<AndroidJavaObject>("getRootWindowInsets"))
                using (var types = new AndroidJavaClass("android.view.WindowInsets$Type"))
                using (var insets = windowInsets.Call<AndroidJavaObject>("getInsetsIgnoringVisibility",
                    types.CallStatic<int>("systemBars") | types.CallStatic<int>("displayCutout")))
                {
                    return new Vector4(insets.Get<int>("left"), insets.Get<int>("top"),
                        insets.Get<int>("right"), insets.Get<int>("bottom"));
                }
            }
            catch (System.Exception)
            {
                return Vector4.zero;
            }
        }
#endif
    }
}
