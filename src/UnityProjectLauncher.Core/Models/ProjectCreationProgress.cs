namespace UnityProjectLauncher.Core.Models;

public sealed class ProjectCreationProgress
{
    public required ProjectCreationStage Stage { get; init; }

    public required string Message { get; init; }

    public string? LogLine { get; init; }
}
