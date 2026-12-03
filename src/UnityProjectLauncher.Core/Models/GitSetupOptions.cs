namespace UnityProjectLauncher.Core.Models;

public sealed class GitSetupOptions
{
    public bool EnableGit { get; set; } = true;

    public bool EnableGitHub { get; set; }

    public string RepositoryName { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public GitHubVisibility Visibility { get; set; } = GitHubVisibility.Private;

    public string DefaultBranch { get; set; } = "main";

    public bool InitializeWithReadme { get; set; }

    public bool EnableGitLfs { get; set; }

    public GitIgnorePreset GitIgnorePreset { get; set; } = GitIgnorePreset.UnityStandard;

    public bool ConfirmOverwriteRemote { get; set; }

    /// <summary>
    /// Optional organization or user login that will own the new repository.
    /// When empty, the authenticated user is used.
    /// </summary>
    public string? DestinationOwner { get; set; }
}
