namespace UnityProjectLauncher.Core.Models;

public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Light;

    /// <summary>
    /// Full path to the default Unity Editor executable (Unity.exe).
    /// </summary>
    public string? DefaultUnityEditorPath { get; set; }

    /// <summary>
    /// Manually added Unity Editor executable paths that should be rediscovered on each scan.
    /// </summary>
    public List<string> ManualUnityEditorPaths { get; set; } = [];

    /// <summary>
    /// Last used parent directory for new Unity-first projects.
    /// </summary>
    public string? LastProjectLocation { get; set; }

    /// <summary>
    /// Last used / preferred parent directory for GitHub-first project workflows.
    /// Defaults to Documents\GitHub when unset.
    /// </summary>
    public string? LastGitHubProjectLocation { get; set; }

    public string? LastCompanyName { get; set; }

    public List<string> RecentGitHubTemplates { get; set; } = [];

    public List<string> RecentGitHubRepositories { get; set; } = [];

    public bool OpenFolderAfterCreate { get; set; } = true;

    public bool OpenUnityAfterCreate { get; set; }

    public bool OpenRiderAfterCreate { get; set; }

    public bool OpenCursorAfterCreate { get; set; }

    public bool OpenGitHubAfterCreate { get; set; }

    public GitIgnorePreset PreferredGitIgnorePreset { get; set; } = GitIgnorePreset.UnityStandard;

    public bool EnableGitLfsByDefault { get; set; }

    public const int MaxRecentGitHubItems = 8;
}
