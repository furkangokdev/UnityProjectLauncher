namespace UnityProjectLauncher.Core.Models;

public sealed class GitHubEnvironmentInfo
{
    public bool IsCliInstalled { get; init; }

    public string? ExecutablePath { get; init; }

    public string? Version { get; init; }

    public bool IsAuthenticated { get; init; }

    public string? AuthenticatedUser { get; init; }

    public string? InstallGuidance { get; init; }

    public string? AuthGuidance { get; init; }
}
