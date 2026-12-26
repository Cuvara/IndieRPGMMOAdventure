namespace Scripts.UI.Settings
{
    using System.Threading;
    using Cysharp.Threading.Tasks;

    /// <summary>The scene-owned session path; signs out and returns to login.</summary>
    public interface ISettingsSession
    {
        bool HasSession { get; }
        UniTask LogoutAsync(CancellationToken cancellationToken);
    }
}
