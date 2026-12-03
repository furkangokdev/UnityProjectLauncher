namespace UnityProjectLauncher.Core.Models;

public sealed class GitEnvironmentInfo
{
    public bool IsInstalled { get; init; }

    public string? ExecutablePath { get; init; }

    public string? Version { get; init; }

    public string? UserName { get; init; }

    public string? UserEmail { get; init; }

    public bool HasUserName => !string.IsNullOrWhiteSpace(UserName);

    public bool HasUserEmail => !string.IsNullOrWhiteSpace(UserEmail);

    public bool IsLfsInstalled { get; init; }

    public string? LfsVersion { get; init; }

    public string? InstallGuidance { get; init; }
}
