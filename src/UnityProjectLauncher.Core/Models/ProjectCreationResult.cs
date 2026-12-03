namespace UnityProjectLauncher.Core.Models;

public sealed class ProjectCreationResult
{
    public required bool Succeeded { get; init; }

    public string? ProjectPath { get; init; }

    public string? ErrorMessage { get; init; }

    public ProjectCreationStage FinalStage { get; init; }

    public static ProjectCreationResult Success(string projectPath) =>
        new()
        {
            Succeeded = true,
            ProjectPath = projectPath,
            FinalStage = ProjectCreationStage.Completed
        };

    public static ProjectCreationResult Failure(string error, ProjectCreationStage stage) =>
        new()
        {
            Succeeded = false,
            ErrorMessage = error,
            FinalStage = stage
        };
}
