using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IGitHubService
{
    Task<GitHubEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default);

    Task<string?> GetAuthenticatedUserAsync(CancellationToken cancellationToken = default);

    Task<GitHubLoginResult> LoginAsync(
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default);

    Task<bool> CheckRepositoryAvailabilityAsync(
        string owner,
        string repositoryName,
        CancellationToken cancellationToken = default);

    Task<string> CreateRepositoryAsync(
        GitSetupOptions options,
        CancellationToken cancellationToken = default);

    Task PushRepositoryAsync(
        string projectPath,
        string remoteName,
        string branch,
        CancellationToken cancellationToken = default);
}
