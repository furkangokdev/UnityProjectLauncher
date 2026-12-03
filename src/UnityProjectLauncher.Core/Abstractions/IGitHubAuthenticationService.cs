using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IGitHubAuthenticationService
{
    Task<GitHubEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default);

    Task<string?> GetAuthenticatedUserAsync(CancellationToken cancellationToken = default);

    Task<GitHubLoginResult> LoginAsync(
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default);
}
