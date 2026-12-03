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
    /// Last used parent directory for new projects.
    /// </summary>
    public string? LastProjectLocation { get; set; }

    public string? LastCompanyName { get; set; }
}
