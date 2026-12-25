using System.Runtime.CompilerServices;

// The report screen's EditMode tests live in their own assembly (NDC.Tests.Editor.UI.Social.Report)
// and drive the ViewModel's internal seams (OpenAsync, PopScreen, Log).
[assembly: InternalsVisibleTo("NDC.Tests.Editor.UI.Social.Report")]
