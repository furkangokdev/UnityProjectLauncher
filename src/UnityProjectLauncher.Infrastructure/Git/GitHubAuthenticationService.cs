using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Git;

public sealed class GitHubAuthenticationService : IGitHubAuthenticationService
{
    private readonly IGitHubService _gitHubService;

    public GitHubAuthenticationService(IGitHubService gitHubService)
    {
        _gitHubService = gitHubService;
    }

    public Task<GitHubEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default) =>
        _gitHubService.DetectEnvironmentAsync(cancellationToken);

    public Task<string?> GetAuthenticatedUserAsync(CancellationToken cancellationToken = default) =>
        _gitHubService.GetAuthenticatedUserAsync(cancellationToken);

    public Task<GitHubLoginResult> LoginAsync(
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default) =>
        _gitHubService.LoginAsync(outputProgress, cancellationToken);
}
