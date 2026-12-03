using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IGitService
{
    Task<GitEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default);

    Task<bool> ValidateExecutableAsync(string? path, CancellationToken cancellationToken = default);

    Task<GitRepositoryStatus> GetRepositoryStatusAsync(
        string projectPath,
        CancellationToken cancellationToken = default);

    Task InitializeRepositoryAsync(
        string projectPath,
        string defaultBranch,
        CancellationToken cancellationToken = default);

    Task ConfigureGitIdentityAsync(
        string projectPath,
        string? userName,
        string? userEmail,
        CancellationToken cancellationToken = default);

    Task WriteUnityGitIgnoreAsync(
        string projectPath,
        GitIgnorePreset preset = GitIgnorePreset.UnityStandard,
        CancellationToken cancellationToken = default);

    Task ConfigureGitLfsAsync(
        string projectPath,
        CancellationToken cancellationToken = default);

    Task CreateInitialCommitAsync(
        string projectPath,
        string message,
        CancellationToken cancellationToken = default);

    Task AddRemoteAsync(
        string projectPath,
        string name,
        string url,
        bool overwriteExisting,
        CancellationToken cancellationToken = default);

    Task PushAsync(
        string projectPath,
        string remoteName,
        string branch,
        CancellationToken cancellationToken = default);
}
