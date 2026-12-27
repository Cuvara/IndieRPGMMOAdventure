/// <summary>
/// Supplies the API Unity's Android player probes during native startup, even for an APK
/// without asset packs, and limits its manifest additions for this PAD-unused project.
/// </summary>
/// <remarks>
/// Native call chain read on 6000.3.9f1; symptom observed on a 6000.6.7f1 device build.
/// UnityInitApplication calls AndroidAssetPacks::InitManager, whose AssetPackManager::Init
/// invokes PlayAssetDeliveryUnityWrapper.init. The wrapper reflects AssetPackManager and
/// constructs it through AssetPackManagerFactory.getInstance.
/// No supported probe-disable switch was found. Supply the API rather than patching Unity.
/// The manifest transform documents which components the factory still requires.
/// Adopting PAD requires removing the stripping rules and reviewing Play Console's
/// foreground-service declaration; starting foreground extraction without its permission
/// would fail. This client never requests asset packs.
/// </remarks>
// Keep the pure transforms and their tests available in editors without Android support.
#if UNITY_ANDROID
public sealed class AndroidAssetDeliveryBuildHook : UnityEditor.Android.IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 1000;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        // Unity passes the unityLibrary root, for both direct builds and exported projects.
        string gradlePath = System.IO.Path.Combine(path, "build.gradle");
        string original = System.IO.File.ReadAllText(gradlePath);
        string updated = AndroidAssetDeliveryGradle.EnsureDependency(original);
        if (updated != original) System.IO.File.WriteAllText(gradlePath, updated);

        string manifestPath = System.IO.Path.Combine(path, "src", "main", "AndroidManifest.xml");
        original = System.IO.File.ReadAllText(manifestPath);
        updated = AndroidAssetDeliveryManifest.EnsureUnusedPadRules(original);
        if (updated != original) System.IO.File.WriteAllText(manifestPath, updated);
    }
}
#endif
