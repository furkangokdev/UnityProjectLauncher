namespace UnityProjectLauncher.Core.Models;

public sealed class GitHubSetupProgress
{
    public required GitHubSetupStage Stage { get; init; }

    public required string Message { get; init; }

    public string? LogLine { get; init; }
}
