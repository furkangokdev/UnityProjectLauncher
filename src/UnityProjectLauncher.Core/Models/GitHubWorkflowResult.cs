namespace UnityProjectLauncher.Core.Models;

public sealed class GitHubWorkflowResult
{
    public bool Succeeded { get; init; }

    public string? ErrorMessage { get; init; }

    public GitHubWorkflowStage FinalStage { get; init; }

    public string? RepositoryUrl { get; init; }

    public string? RepositoryFullName { get; init; }

    public string? LocalPath { get; init; }

    public string? DetectedUnityVersion { get; init; }

    public bool IsUnityProject { get; init; }

    public string? RecommendedEditorPath { get; init; }

    public string? RecommendedEditorVersion { get; init; }

    public string? Warning { get; init; }

    public string SyncStatus { get; init; } = "Unknown";

    public static GitHubWorkflowResult Success(
        string repositoryUrl,
        string repositoryFullName,
        string localPath,
        UnityProjectDetectionResult detection,
        string? recommendedEditorPath,
        string? recommendedEditorVersion) =>
        new()
        {
            Succeeded = true,
            FinalStage = GitHubWorkflowStage.Completed,
            RepositoryUrl = repositoryUrl,
            RepositoryFullName = repositoryFullName,
            LocalPath = localPath,
            DetectedUnityVersion = detection.DetectedVersion,
            IsUnityProject = detection.IsUnityProject,
            RecommendedEditorPath = recommendedEditorPath,
            RecommendedEditorVersion = recommendedEditorVersion,
            Warning = detection.Warning,
            SyncStatus = "Cloned"
        };

    public static GitHubWorkflowResult Failure(
        string error,
        GitHubWorkflowStage stage,
        string? repositoryUrl = null,
        string? localPath = null,
        string syncStatus = "Failed") =>
        new()
        {
            Succeeded = false,
            ErrorMessage = error,
            FinalStage = stage,
            RepositoryUrl = repositoryUrl,
            LocalPath = localPath,
            SyncStatus = syncStatus
        };
}
