using System;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Tests.Editor.Build
{
    public class AndroidAssetDeliveryBuildHookTests
    {
        [TestCase("\n")]
        [TestCase("\r\n")]
        public void EnsureDependency_AddsOneRuntimeDependencyAndIsIdempotent(string newline)
        {
            string original = "apply plugin: 'com.android.library'" + newline
                + "dependencies {" + newline
                + "    implementation fileTree(dir: 'libs', include: ['*.jar'])" + newline
                + "}" + newline
                + "android { namespace 'com.unity3d.player' }" + newline;

            string result = AndroidAssetDeliveryGradle.EnsureDependency(original);

            Assert.That(result, Does.StartWith(original), "Existing Gradle configuration must survive unchanged.");
            Assert.That(result, Does.Contain("implementation 'com.google.android.play:asset-delivery:2.3.0'"));
            Assert.That(Regex.Matches(result, Regex.Escape(AndroidAssetDeliveryGradle.Dependency)).Count, Is.EqualTo(1));
            Assert.That(AndroidAssetDeliveryGradle.EnsureDependency(result), Is.EqualTo(result));
            if (newline == "\r\n") Assert.That(result.Replace("\r\n", string.Empty), Does.Not.Contain("\n"));
        }

        [TestCase("implementation 'com.google.android.play:asset-delivery:2.3.0'")]
        [TestCase("api(\"com.google.android.play:asset-delivery:2.2.2\")")]
        [TestCase("runtimeOnly 'com.google.android.play:asset-delivery:2.3.0'")]
        public void EnsureDependency_PreservesAnExistingRuntimeDeclaration(string declaration)
        {
            string original = "dependencies {\n    " + declaration + "\n}\n";

            Assert.That(AndroidAssetDeliveryGradle.EnsureDependency(original), Is.EqualTo(original));
        }

        [TestCase("// implementation 'com.google.android.play:asset-delivery:2.3.0'")]
        [TestCase("/*\nimplementation 'com.google.android.play:asset-delivery:2.3.0'\n*/")]
        [TestCase("implementation 'com.google.android.play:asset-delivery-ktx:2.3.0'")]
        [TestCase("compileOnly 'com.google.android.play:asset-delivery:2.3.0'")]
        public void EnsureDependency_ControlDoesNotMistakeOtherTextForRuntimeDependency(string control)
        {
            string original = "dependencies {\n    " + control + "\n}\n";
            string result = AndroidAssetDeliveryGradle.EnsureDependency(original);

            Assert.That(result, Does.StartWith(original));
            Assert.That(result.Length, Is.GreaterThan(original.Length), "Control must still add the runtime API.");
            Assert.That(AndroidAssetDeliveryGradle.EnsureDependency(result), Is.EqualTo(result));
        }

        [Test]
        public void EnsureDependency_NullInputFailsClearly()
        {
            Assert.Throws<ArgumentNullException>(() => AndroidAssetDeliveryGradle.EnsureDependency(null));
        }
    }
}
