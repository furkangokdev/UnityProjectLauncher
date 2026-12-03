namespace UnityProjectLauncher.Core.Models;

public sealed class GitHubWorkflowProgress
{
    public required GitHubWorkflowStage Stage { get; init; }

    public required string Message { get; init; }

    public string? LogLine { get; init; }
}
