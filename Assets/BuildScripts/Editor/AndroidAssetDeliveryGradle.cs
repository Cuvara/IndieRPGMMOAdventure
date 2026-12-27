using System;
using System.Text.RegularExpressions;

/// <summary>Supplies the runtime API required by Unity's Android startup probe.</summary>
public static class AndroidAssetDeliveryGradle
{
    // Version verified in Google's Maven metadata and 2.3.0 POM:
    // https://dl.google.com/dl/android/maven2/com/google/android/play/asset-delivery/maven-metadata.xml
    // https://dl.google.com/dl/android/maven2/com/google/android/play/asset-delivery/2.3.0/asset-delivery-2.3.0.pom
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
