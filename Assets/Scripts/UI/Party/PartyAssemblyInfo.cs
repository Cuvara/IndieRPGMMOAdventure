using System.Runtime.CompilerServices;

// The party screen's EditMode tests live in their own assembly (NDC.Tests.Editor.Party, next to
// the PartyService tests) and drive the ViewModel's and the toggle's internal seams.
[assembly: InternalsVisibleTo("NDC.Tests.Editor.Party")]
