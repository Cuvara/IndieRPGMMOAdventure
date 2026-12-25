using System.Runtime.CompilerServices;

// The matchmaking screen's EditMode tests live in their own assembly
// (NDC.Tests.Editor.UI.Social.Matchmaking) and drive the ViewModel's and the toggle's internal
// seams (OpenAsync, PopScreen, Log).
[assembly: InternalsVisibleTo("NDC.Tests.Editor.UI.Social.Matchmaking")]
