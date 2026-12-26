namespace Scripts.UI.Settings
{
    using System.Collections.Generic;
    using Cuvara.UIToolkit.Flow;
    using UnityEngine;

    /// <summary>Runtime seam so ViewModel tests do not change the Editor's quality or audio.</summary>
    public interface ISettingsRuntime
    {
        IReadOnlyList<string> QualityNames { get; }
        void Apply(SettingsModel settings);
    }

    /// <summary>The package already applies master audio, quality, fullscreen and VSync.</summary>
    public sealed class SettingsRuntime : ISettingsRuntime
    {
        public IReadOnlyList<string> QualityNames => QualitySettings.names;
        public void Apply(SettingsModel settings) => settings.Apply();
    }
}
