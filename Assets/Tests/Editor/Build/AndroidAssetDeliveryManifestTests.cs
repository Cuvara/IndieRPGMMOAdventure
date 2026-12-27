using System;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;

namespace Tests.Editor.Build
{
    public class AndroidAssetDeliveryManifestTests
    {
        private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";
        private static readonly XNamespace Tools = "http://schemas.android.com/tools";

        [TestCase("<manifest><application /></manifest>")]
        [TestCase("<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" "
            + "xmlns:tools=\"http://schemas.android.com/tools\">\r\n<application />\r\n</manifest>")]
        public void EnsureUnusedPadRules_AddsMergeDirectivesAndIsIdempotent(string original)
        {
            string result = AndroidAssetDeliveryManifest.EnsureUnusedPadRules(original);
            var root = XDocument.Parse(result).Root;

            Assert.That(root.GetNamespaceOfPrefix("tools"), Is.EqualTo(Tools));
            Assert.That(root.GetNamespaceOfPrefix("android"), Is.EqualTo(Android));
            Assert.That(root.Elements("uses-permission").Count(), Is.EqualTo(4));
            foreach (string permission in new[] { "FOREGROUND_SERVICE", "FOREGROUND_SERVICE_DATA_SYNC" })
            {
                var entry = Named(root, "uses-permission", "android.permission." + permission);
                Assert.That((string)entry.Attribute(Tools + "node"), Is.EqualTo("remove"));
                Assert.That(entry.Attribute(Tools + "selector"), Is.Null, "Foreground permissions must be absent entirely.");
            }
            foreach (string permission in new[] { "RECEIVE_BOOT_COMPLETED", "WAKE_LOCK" })
            {
                var entry = Named(root, "uses-permission", "android.permission." + permission);
                Assert.That((string)entry.Attribute(Tools + "node"), Is.EqualTo("remove"));
                Assert.That((string)entry.Attribute(Tools + "selector"), Is.EqualTo("androidx.work"));
            }

            var application = root.Element("application");
            Assert.That(application.Elements("service").Count(), Is.EqualTo(2));
            foreach (string name in new[] { "AssetPackExtractionService", "ExtractionForegroundService" })
            {
                var service = Named(application, "service", "com.google.android.play.core.assetpacks." + name);
                Assert.That((string)service.Attribute(Tools + "node"), Is.EqualTo("merge"), "Factory still enables these services.");
                Assert.That((string)service.Attribute(Android + "exported"), Is.EqualTo("false"));
                Assert.That((string)service.Attribute(Tools + "replace"), Does.Contain("android:exported"));
            }
            var foreground = Named(application, "service", "com.google.android.play.core.assetpacks.ExtractionForegroundService");
            Assert.That((string)foreground.Attribute(Tools + "remove"), Is.EqualTo("android:foregroundServiceType"));
            var receiver = Named(application, "receiver", "com.google.android.play.core.assetpacks.SessionStateBroadcastReceiver");
            Assert.That((string)receiver.Attribute(Tools + "node"), Is.EqualTo("remove"));

            var provider = Named(application, "provider", "androidx.startup.InitializationProvider");
            Assert.That((string)provider.Attribute(Tools + "node"), Is.EqualTo("merge"));
            Assert.That((string)provider.Attribute(Android + "authorities"), Is.EqualTo("${applicationId}.androidx-startup"));
            Assert.That((string)provider.Attribute(Android + "exported"), Is.EqualTo("false"));
            var initializer = Named(provider, "meta-data", "androidx.work.WorkManagerInitializer");
            Assert.That((string)initializer.Attribute(Tools + "node"), Is.EqualTo("remove"));
            Assert.That(AndroidAssetDeliveryManifest.EnsureUnusedPadRules(result), Is.EqualTo(result));
        }

        [Test]
        public void EnsureUnusedPadRules_ControlPreservesUnrelatedManifestAndStartupInitializers()
        {
            const string original = "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\">"
                + "<!-- keep this -->"
                + "<uses-permission android:name=\"android.permission.INTERNET\" />"
                + "<uses-permission android:name=\"android.permission.ACCESS_NETWORK_STATE\" />"
                + "<application android:label=\"Game\">"
                + "<activity android:name=\"com.unity3d.player.UnityPlayerActivity\" android:exported=\"true\" />"
                + "<service android:name=\"example.KeepService\" android:exported=\"false\" />"
                + "<receiver android:name=\"example.KeepReceiver\" android:enabled=\"true\" />"
                + "<provider android:name=\"androidx.startup.InitializationProvider\" "
                + "android:authorities=\"example.custom-startup\" android:exported=\"false\">"
                + "<meta-data android:name=\"example.KeepInitializer\" android:value=\"androidx.startup\" />"
                + "<meta-data android:name=\"androidx.work.WorkManagerInitializer\" android:value=\"androidx.startup\" />"
                + "</provider></application></manifest>";
            var before = XDocument.Parse(original).Root;
            string result = AndroidAssetDeliveryManifest.EnsureUnusedPadRules(original);
            var after = XDocument.Parse(result).Root;

            Assert.That(result, Does.Contain("<!-- keep this -->"));
            foreach (string permission in new[] { "INTERNET", "ACCESS_NETWORK_STATE" })
                Assert.That(XNode.DeepEquals(Named(before, "uses-permission", "android.permission." + permission),
                    Named(after, "uses-permission", "android.permission." + permission)), Is.True);
            var beforeApp = before.Element("application");
            var afterApp = after.Element("application");
            Assert.That((string)afterApp.Attribute(Android + "label"), Is.EqualTo("Game"));
            foreach (string tag in new[] { "activity", "service", "receiver" })
                Assert.That(XNode.DeepEquals(beforeApp.Element(tag), afterApp.Element(tag)), Is.True,
                    "Control element must survive: " + tag);
            var beforeProvider = Named(beforeApp, "provider", "androidx.startup.InitializationProvider");
            var afterProvider = Named(afterApp, "provider", "androidx.startup.InitializationProvider");
            Assert.That((string)afterProvider.Attribute(Android + "authorities"), Is.EqualTo("example.custom-startup"));
            Assert.That(XNode.DeepEquals(Named(beforeProvider, "meta-data", "example.KeepInitializer"),
                Named(afterProvider, "meta-data", "example.KeepInitializer")), Is.True);
            Assert.That(afterProvider.Elements("meta-data").Count(), Is.EqualTo(2));
            Assert.That(AndroidAssetDeliveryManifest.EnsureUnusedPadRules(result), Is.EqualTo(result));
        }

        [Test]
        public void EnsureUnusedPadRules_UpdatesExistingServicesAndPreservesOtherMergeAttributes()
        {
            const string original = "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\" "
                + "xmlns:tools=\"http://schemas.android.com/tools\"><application>"
                + "<service android:name=\"com.google.android.play.core.assetpacks.ExtractionForegroundService\" "
                + "android:exported=\"true\" android:enabled=\"false\" android:foregroundServiceType=\"dataSync\" "
                + "tools:replace=\"android:enabled\" tools:remove=\"android:permission\" />"
                + "</application></manifest>";

            string result = AndroidAssetDeliveryManifest.EnsureUnusedPadRules(original);
            var application = XDocument.Parse(result).Root.Element("application");
            var service = Named(application, "service", "com.google.android.play.core.assetpacks.ExtractionForegroundService");

            Assert.That(application.Elements("service").Count(), Is.EqualTo(2), "Existing service is updated, not duplicated.");
            Assert.That(service.Attribute(Android + "foregroundServiceType"), Is.Null);
            Assert.That((string)service.Attribute(Android + "enabled"), Is.EqualTo("false"));
            Assert.That((string)service.Attribute(Android + "exported"), Is.EqualTo("false"));
            Assert.That((string)service.Attribute(Tools + "replace"), Is.EqualTo("android:enabled,android:exported"));
            Assert.That((string)service.Attribute(Tools + "remove"), Is.EqualTo("android:permission,android:foregroundServiceType"));
            Assert.That(AndroidAssetDeliveryManifest.EnsureUnusedPadRules(result), Is.EqualTo(result));
        }

        [Test]
        public void EnsureUnusedPadRules_NullInputFailsClearly()
        {
            Assert.Throws<ArgumentNullException>(() => AndroidAssetDeliveryManifest.EnsureUnusedPadRules(null));
        }

        [Test]
        public void EnsureUnusedPadRules_WrongRootFailsClearly()
        {
            Assert.Throws<ArgumentException>(() => AndroidAssetDeliveryManifest.EnsureUnusedPadRules("<application />"));
        }

        private static XElement Named(XElement parent, string tag, string name)
        {
            return parent.Elements(tag).Single(element => (string)element.Attribute(Android + "name") == name);
        }
    }
}
