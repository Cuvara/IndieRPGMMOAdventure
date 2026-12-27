using System;
using System.Linq;
using System.Xml;

/// <summary>Constrains the manifest of a player that supplies the PAD API but never requests asset packs.</summary>
internal static class AndroidAssetDeliveryManifest
{
    private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";
    private const string ToolsNamespace = "http://schemas.android.com/tools";

    // Names and default attributes were read from AndroidManifest.xml in these Google Maven AARs:
    // https://dl.google.com/dl/android/maven2/com/google/android/play/asset-delivery/2.3.0/asset-delivery-2.3.0.aar
    // https://dl.google.com/dl/android/maven2/androidx/work/work-runtime/2.9.1/work-runtime-2.9.1.aar
    // PAD 2.3.0 bytecode: AssetPackManagerFactory -> d -> cl.a -> s.a -> internal.af.a
    // enables both extraction services without inspecting exported. Removing either service
    // would make PackageManager throw for a missing component. Keep both, non-exported.
    // registerListener uses internal.n's dynamically registered internal.l receiver, not the
    // manifest SessionStateBroadcastReceiver. The sole WorkManager.getInstance call is y.a;
    // cl stores y as a lazy provider for cw/cv (extraction), outside the factory/Unity init path.
    // Therefore the manifest receiver and WorkManager's automatic initializer can be removed.
    internal static string EnsureUnusedPadRules(string manifest)
    {
        if (manifest == null) throw new ArgumentNullException(nameof(manifest));

        var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
        document.LoadXml(manifest);
        var root = document.DocumentElement;
        if (root == null || root.Name != "manifest")
            throw new ArgumentException("Expected an Android manifest root.", nameof(manifest));

        root.SetAttribute("xmlns:android", AndroidNamespace);
        root.SetAttribute("xmlns:tools", ToolsNamespace);

        RemovePermission(root, "android.permission.FOREGROUND_SERVICE");
        RemovePermission(root, "android.permission.FOREGROUND_SERVICE_DATA_SYNC");
        // Limit these rules to work-runtime; another library may need its own boot/wake permission.
        RemovePermission(root, "android.permission.RECEIVE_BOOT_COMPLETED", "androidx.work");
        RemovePermission(root, "android.permission.WAKE_LOCK", "androidx.work");

        var application = EnsureElement(root, "application");
        KeepExtractionService(application, "com.google.android.play.core.assetpacks.AssetPackExtractionService");
        var foreground = KeepExtractionService(application,
            "com.google.android.play.core.assetpacks.ExtractionForegroundService");
        foreground.RemoveAttribute("foregroundServiceType", AndroidNamespace);
        AddToolsAttributeName(foreground, "remove", "android:foregroundServiceType");

        var receiver = EnsureElement(application, "receiver",
            "com.google.android.play.core.assetpacks.SessionStateBroadcastReceiver");
        SetAttribute(receiver, "tools", "node", ToolsNamespace, "remove");

        // Keep the startup provider, its authorities and every unrelated initializer.
        var provider = EnsureElement(application, "provider", "androidx.startup.InitializationProvider");
        if (!provider.HasAttribute("authorities", AndroidNamespace))
            SetAttribute(provider, "android", "authorities", AndroidNamespace, "${applicationId}.androidx-startup");
        if (!provider.HasAttribute("exported", AndroidNamespace))
            SetAttribute(provider, "android", "exported", AndroidNamespace, "false");
        SetAttribute(provider, "tools", "node", ToolsNamespace, "merge");
        var initializer = EnsureElement(provider, "meta-data", "androidx.work.WorkManagerInitializer");
        SetAttribute(initializer, "tools", "node", ToolsNamespace, "remove");

        return document.OuterXml;
    }

    private static void RemovePermission(XmlElement manifest, string name, string selector = null)
    {
        var permission = EnsureElement(manifest, "uses-permission", name);
        SetAttribute(permission, "tools", "node", ToolsNamespace, "remove");
        if (selector != null) SetAttribute(permission, "tools", "selector", ToolsNamespace, selector);
    }

    private static XmlElement KeepExtractionService(XmlElement application, string name)
    {
        var service = EnsureElement(application, "service", name);
        SetAttribute(service, "tools", "node", ToolsNamespace, "merge");
        SetAttribute(service, "android", "exported", AndroidNamespace, "false");
        AddToolsAttributeName(service, "replace", "android:exported");
        return service;
    }

    private static void AddToolsAttributeName(XmlElement element, string attribute, string name)
    {
        var existing = element.GetAttribute(attribute, ToolsNamespace);
        if (existing.Split(',').Any(value => value.Trim() == name)) return;
        SetAttribute(element, "tools", attribute, ToolsNamespace,
            string.IsNullOrWhiteSpace(existing) ? name : existing + "," + name);
    }

    private static XmlElement EnsureElement(XmlElement parent, string tag, string name = null)
    {
        var element = parent.ChildNodes.OfType<XmlElement>().FirstOrDefault(child =>
            child.Name == tag && (name == null || child.GetAttribute("name", AndroidNamespace) == name));
        if (element != null) return element;

        element = parent.OwnerDocument.CreateElement(tag);
        if (name != null) SetAttribute(element, "android", "name", AndroidNamespace, name);
        parent.AppendChild(element);
        return element;
    }

    private static void SetAttribute(XmlElement element, string prefix, string name, string xmlNamespace, string value)
    {
        var attribute = element.GetAttributeNode(name, xmlNamespace);
        if (attribute == null)
        {
            attribute = element.OwnerDocument.CreateAttribute(prefix, name, xmlNamespace);
            element.Attributes.Append(attribute);
        }
        attribute.Value = value;
    }
}
