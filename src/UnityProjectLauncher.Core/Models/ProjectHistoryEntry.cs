namespace UnityProjectLauncher.Core.Models;

public sealed class ProjectHistoryEntry
{
    public required string ProjectName { get; init; }

    public string CompanyName { get; init; } = string.Empty;

    public string Namespace { get; init; } = string.Empty;

    public string UnityVersion { get; init; } = string.Empty;

    public string Template { get; init; } = string.Empty;

    public required string ProjectPath { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public bool GitEnabled { get; set; }

    public bool GitHubEnabled { get; set; }

    public string? RepositoryUrl { get; set; }

    public string? RepositoryVisibility { get; set; }

    public string? BranchName { get; set; }

    public string? LastSynchronizationStatus { get; set; }
}
