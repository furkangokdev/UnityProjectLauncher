using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IProjectWorkflowService
{
    Task<GitHubWorkflowResult> RunGitHubFirstWorkflowAsync(
        GitHubWorkflowOptions options,
        IProgress<GitHubWorkflowProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
