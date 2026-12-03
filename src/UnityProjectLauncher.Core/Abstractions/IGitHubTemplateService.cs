using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IGitHubTemplateService
{
    Task<IReadOnlyList<GitHubRepositoryInfo>> ListTemplateRepositoriesAsync(
        string? search = null,
        CancellationToken cancellationToken = default);

    Task<string> CreateRepositoryFromTemplateAsync(
        string templateFullName,
        GitSetupOptions destination,
        CancellationToken cancellationToken = default);
}
