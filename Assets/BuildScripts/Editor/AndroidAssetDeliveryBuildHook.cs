using System;
using System.Text.RegularExpressions;

/// <summary>
/// Supplies the API Unity's Android player probes during native startup, even for an APK
/// without asset packs. This project does not use Play Asset Delivery for its content.
/// </summary>
/// <remarks>
/// Unity 6000.3.9f1: UnityInitApplication calls AndroidAssetPacks::InitManager, whose
/// AssetPackManager::Init invokes PlayAssetDeliveryUnityWrapper.init. The wrapper loads
/// com.google.android.play.core.assetpacks.AssetPackManager by reflection.
/// No supported probe-disable switch was found. Supply the API rather than patching Unity.
/// Version verified against Google's Maven metadata and POM:
/// https://dl.google.com/dl/android/maven2/com/google/android/play/asset-delivery/maven-metadata.xml
/// https://dl.google.com/dl/android/maven2/com/google/android/play/asset-delivery/2.3.0/asset-delivery-2.3.0.pom
/// </remarks>
public static class AndroidAssetDeliveryGradle
{
    internal const string Dependency = "com.google.android.play:asset-delivery:2.3.0";

    // Preserve a dependency already supplied by Unity or a plugin, including its version.
    // Ignore commented declarations so they cannot suppress the runtime dependency.
    private static readonly Regex BlockComments = new Regex(@"/\*[\s\S]*?\*/");
    private static readonly Regex ExistingDependency = new Regex(
        @"(?m)^[ \t]*(?:implementation|api|runtimeOnly)[ \t]*(?:\([ \t]*)?['""]com\.google\.android\.play:asset-delivery:[^'""\r\n]+['""]");

    internal static string EnsureDependency(string gradle)
    {
        if (gradle == null) throw new ArgumentNullException(nameof(gradle));
        if (ExistingDependency.IsMatch(BlockComments.Replace(gradle, string.Empty))) return gradle;

        string newline = gradle.Contains("\r\n") ? "\r\n" : "\n";
        // Gradle permits multiple top-level dependencies blocks. Appending one avoids
        // accidentally modifying a buildscript dependencies block or parsing nested Groovy.
        return gradle + newline + "// Required by Unity's Android player startup probe." + newline
            + "dependencies {" + newline
            + "    implementation '" + Dependency + "'" + newline
            + "}" + newline;
    }
}

// Keep the pure transform and its tests available in editors without Android support.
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
    }
}
#endif
