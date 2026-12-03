namespace UnityProjectLauncher.Core.Models;

public sealed class GitHubRepositoryInfo
{
    public required string Name { get; init; }

    public required string Owner { get; init; }

    public required string FullName { get; init; }

    public string? Description { get; init; }

    public required string Url { get; init; }

    public string? CloneUrl { get; init; }

    public bool IsPrivate { get; init; }

    public bool IsTemplate { get; init; }

    public string Visibility => IsPrivate ? "Private" : "Public";
}
