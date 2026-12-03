namespace UnityProjectLauncher.Core.Models;

public sealed class GitHubWorkflowOptions
{
    public GitHubWorkflowSourceKind SourceKind { get; set; }

    public string? TemplateFullName { get; set; }

    public string? SourceRepositoryFullName { get; set; }

    public string? SourceRepositoryUrl { get; set; }

    public string DestinationOwner { get; set; } = string.Empty;

    public string RepositoryName { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public GitHubVisibility Visibility { get; set; } = GitHubVisibility.Private;

    public string LocalParentFolder { get; set; } = string.Empty;

    public string LocalFolderName { get; set; } = string.Empty;

    /// <summary>
    /// When true, reuse an already-created destination repository during retries
    /// instead of failing on name conflicts.
    /// </summary>
    public bool AllowReuseExistingDestinationRepository { get; set; }
}
