namespace Tests.Editor.Characters
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Scripts.UI.Characters;

    /// <summary>
    /// An <see cref="ICharacterRosterService"/> whose requests stay pending until the test
    /// settles them. No <c>RunContinuationsAsynchronously</c>: settling a request resumes the
    /// ViewModel inline, on the test thread.
    /// </summary>
    internal sealed class FakeCharacterRosterService : ICharacterRosterService
    {
        public TaskCompletionSource<CharacterRosterSnapshot> List = new TaskCompletionSource<CharacterRosterSnapshot>();
        public TaskCompletionSource<CharacterRosterEntry> Create = new TaskCompletionSource<CharacterRosterEntry>();
        public TaskCompletionSource<bool> Delete = new TaskCompletionSource<bool>();
        public readonly List<string> CreatedNames = new List<string>();
        public readonly List<string> DeletedIds = new List<string>();
        public int ListCalls;

        public int CreateCalls => this.CreatedNames.Count;

        public int DeleteCalls => this.DeletedIds.Count;

        public static CharacterRosterSnapshot Roster(int maxSlots, params CharacterRosterEntry[] characters)
        {
            return new CharacterRosterSnapshot(characters, maxSlots);
        }

        public Task<CharacterRosterSnapshot> ListAsync(CancellationToken cancellationToken)
        {
            ++this.ListCalls;
            return Track(this.List, cancellationToken);
        }

        public Task<CharacterRosterEntry> CreateAsync(string name, CancellationToken cancellationToken)
        {
            this.CreatedNames.Add(name);
            return Track(this.Create, cancellationToken);
        }

        public Task DeleteAsync(string characterId, CancellationToken cancellationToken)
        {
            this.DeletedIds.Add(characterId);
            return Track(this.Delete, cancellationToken);
        }

        /// <summary>Starts a fresh pending list request (for a retry after a failure).</summary>
        public void ResetList()
        {
            this.List = new TaskCompletionSource<CharacterRosterSnapshot>();
        }

        private static Task<T> Track<T>(TaskCompletionSource<T> source, CancellationToken cancellationToken)
        {
            cancellationToken.Register(() => source.TrySetCanceled(cancellationToken));
            return source.Task;
        }
    }
}
