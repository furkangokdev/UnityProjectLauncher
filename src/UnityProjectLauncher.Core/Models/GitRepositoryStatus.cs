namespace UnityProjectLauncher.Core.Models;

public sealed class GitRepositoryStatus
{
    public bool IsRepository { get; init; }

    public string? CurrentBranch { get; init; }

    public bool HasUncommittedChanges { get; init; }

    public IReadOnlyList<string> Remotes { get; init; } = [];

    public string? OriginUrl { get; init; }
}
