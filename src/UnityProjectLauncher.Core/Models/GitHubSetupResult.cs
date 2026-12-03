namespace UnityProjectLauncher.Core.Models;

public sealed class GitHubSetupResult
{
    public required bool Succeeded { get; init; }

    public bool LocalGitSucceeded { get; init; }

    public bool GitHubSucceeded { get; init; }

    public string? RepositoryUrl { get; init; }

    public string? BranchName { get; init; }

    public string? ErrorMessage { get; init; }

    public GitHubSetupStage FinalStage { get; init; }

    public string SyncStatus { get; init; } = "Unknown";

    public static GitHubSetupResult Success(string? repositoryUrl, string branch, bool githubSucceeded) =>
        new()
        {
            Succeeded = true,
            LocalGitSucceeded = true,
            GitHubSucceeded = githubSucceeded,
            RepositoryUrl = repositoryUrl,
            BranchName = branch,
            FinalStage = GitHubSetupStage.Completed,
            SyncStatus = githubSucceeded ? "Synced" : "LocalOnly"
        };

    public static GitHubSetupResult Failure(
        string error,
        GitHubSetupStage stage,
        bool localGitSucceeded = false,
        string? repositoryUrl = null,
        string syncStatus = "Failed") =>
        new()
        {
            Succeeded = false,
            LocalGitSucceeded = localGitSucceeded,
            GitHubSucceeded = false,
            RepositoryUrl = repositoryUrl,
            ErrorMessage = error,
            FinalStage = stage,
            SyncStatus = syncStatus
        };
}
