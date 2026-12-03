using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IGitHubRepositoryService
{
    Task<string?> GetReadmePreviewAsync(
        string fullName,
        int maxLines = 40,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GitHubRepositoryInfo>> ListRepositoriesAsync(
        string? search = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ListOwnerLoginsAsync(CancellationToken cancellationToken = default);

    Task<GitHubRepositoryInfo?> GetRepositoryAsync(
        string owner,
        string name,
        CancellationToken cancellationToken = default);

    Task<bool> CheckRepositoryAvailabilityAsync(
        string owner,
        string repositoryName,
        CancellationToken cancellationToken = default);
}
