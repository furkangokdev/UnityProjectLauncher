using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IGitHubSetupService
{
    Task<GitHubSetupResult> SetupAsync(
        string projectPath,
        GitSetupOptions options,
        IProgress<GitHubSetupProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
