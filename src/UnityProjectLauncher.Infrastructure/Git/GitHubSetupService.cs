using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Git;

public sealed class GitHubSetupService : IGitHubSetupService
{
    private readonly IGitService _gitService;
    private readonly IGitHubService _gitHubService;
    private readonly ILogger<GitHubSetupService> _logger;

    public GitHubSetupService(
        IGitService gitService,
        IGitHubService gitHubService,
        ILogger<GitHubSetupService> logger)
    {
        _gitService = gitService;
        _gitHubService = gitHubService;
        _logger = logger;
    }

    public async Task<GitHubSetupResult> SetupAsync(
        string projectPath,
        GitSetupOptions options,
        IProgress<GitHubSetupProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!options.EnableGit && !options.EnableGitHub)
        {
            return new GitHubSetupResult
            {
                Succeeded = true,
                LocalGitSucceeded = false,
                GitHubSucceeded = false,
                BranchName = options.DefaultBranch,
                FinalStage = GitHubSetupStage.Completed,
                SyncStatus = "Skipped"
            };
        }

        // GitHub requires local Git.
        if (options.EnableGitHub)
        {
            options.EnableGit = true;
        }

        string? repositoryUrl = null;
        var branch = string.IsNullOrWhiteSpace(options.DefaultBranch) ? "main" : options.DefaultBranch.Trim();
        var localGitSucceeded = false;

        try
        {
            Report(progress, GitHubSetupStage.CheckingGit, "Checking Git…");
            var gitEnv = await _gitService.DetectEnvironmentAsync(cancellationToken).ConfigureAwait(false);
            if (!gitEnv.IsInstalled)
            {
                return Fail(gitEnv.InstallGuidance ?? "Git is not installed.", GitHubSetupStage.CheckingGit);
            }

            Report(progress, GitHubSetupStage.CheckingGit, $"Git detected: {gitEnv.Version}", gitEnv.Version);

            if (options.EnableGitHub)
            {
                Report(progress, GitHubSetupStage.CheckingGitHubCli, "Checking GitHub CLI…");
                var ghEnv = await _gitHubService.DetectEnvironmentAsync(cancellationToken).ConfigureAwait(false);
                if (!ghEnv.IsCliInstalled)
                {
                    return Fail(
                        ghEnv.InstallGuidance ?? "GitHub CLI is not installed.",
                        GitHubSetupStage.CheckingGitHubCli,
                        localGitSucceeded: false);
                }

                Report(progress, GitHubSetupStage.VerifyingAuthentication, "Verifying GitHub authentication…");
                if (!ghEnv.IsAuthenticated)
                {
                    return Fail(
                        ghEnv.AuthGuidance ?? "GitHub authentication is required.",
                        GitHubSetupStage.VerifyingAuthentication);
                }

                Report(
                    progress,
                    GitHubSetupStage.VerifyingAuthentication,
                    $"Authenticated as {ghEnv.AuthenticatedUser}",
                    ghEnv.AuthenticatedUser);

                if (!RepositoryNameValidator.IsValid(options.RepositoryName, out var nameError))
                {
                    return Fail(nameError!, GitHubSetupStage.VerifyingAuthentication);
                }
            }

            Report(progress, GitHubSetupStage.ConfiguringGit, "Configuring Git…");
            await _gitService.WriteUnityGitIgnoreAsync(
                projectPath,
                options.GitIgnorePreset,
                cancellationToken).ConfigureAwait(false);
            Report(progress, GitHubSetupStage.ConfiguringGit, "Wrote Unity .gitignore", "Wrote .gitignore");

            if (options.InitializeWithReadme)
            {
                EnsureLocalReadme(projectPath, options);
                Report(progress, GitHubSetupStage.ConfiguringGit, "Ensured README.md", "README.md");
            }

            if (options.EnableGitLfs)
            {
                await _gitService.ConfigureGitLfsAsync(projectPath, cancellationToken).ConfigureAwait(false);
                Report(progress, GitHubSetupStage.ConfiguringGit, "Configured Git LFS", "Configured Git LFS");
            }

            Report(progress, GitHubSetupStage.InitializingRepository, "Initializing repository…");
            await _gitService.InitializeRepositoryAsync(projectPath, branch, cancellationToken)
                .ConfigureAwait(false);

            if (!gitEnv.HasUserName || !gitEnv.HasUserEmail)
            {
                Report(
                    progress,
                    GitHubSetupStage.ConfiguringGit,
                    "Git user.name/user.email are not set globally. Configure them before committing if commit fails.");
            }

            Report(progress, GitHubSetupStage.CreatingInitialCommit, "Creating initial commit…");
            await _gitService.CreateInitialCommitAsync(
                projectPath,
                "Initial commit",
                cancellationToken).ConfigureAwait(false);
            localGitSucceeded = true;

            if (!options.EnableGitHub)
            {
                Report(progress, GitHubSetupStage.Completed, "Local Git repository ready.");
                return GitHubSetupResult.Success(null, branch, githubSucceeded: false);
            }

            Report(progress, GitHubSetupStage.CreatingGitHubRepository, "Creating GitHub repository…");
            var user = await _gitHubService.GetAuthenticatedUserAsync(cancellationToken).ConfigureAwait(false)
                       ?? throw new InvalidOperationException("GitHub authentication is required.");
            var available = await _gitHubService
                .CheckRepositoryAvailabilityAsync(user, options.RepositoryName, cancellationToken)
                .ConfigureAwait(false);
            if (!available && !options.ConfirmOverwriteRemote)
            {
                var existingStatus = await _gitService.GetRepositoryStatusAsync(projectPath, cancellationToken)
                    .ConfigureAwait(false);
                var expectedSuffix = $"/{user}/{options.RepositoryName}";
                var originMatches = !string.IsNullOrWhiteSpace(existingStatus.OriginUrl) &&
                                    existingStatus.OriginUrl.Contains(
                                        expectedSuffix,
                                        StringComparison.OrdinalIgnoreCase);
                if (!originMatches)
                {
                    return Fail(
                        $"A GitHub repository named '{options.RepositoryName}' already exists for '{user}'. Choose another name.",
                        GitHubSetupStage.CreatingGitHubRepository,
                        localGitSucceeded: true);
                }
            }

            repositoryUrl = await _gitHubService.CreateRepositoryAsync(options, cancellationToken)
                .ConfigureAwait(false);
            Report(progress, GitHubSetupStage.CreatingGitHubRepository, $"Repository: {repositoryUrl}", repositoryUrl);

            Report(progress, GitHubSetupStage.ConnectingRemote, "Connecting remote…");
            await _gitService.AddRemoteAsync(
                projectPath,
                "origin",
                repositoryUrl,
                overwriteExisting: options.ConfirmOverwriteRemote,
                cancellationToken).ConfigureAwait(false);

            Report(progress, GitHubSetupStage.PushingProject, "Pushing project…");
            await _gitHubService.PushRepositoryAsync(projectPath, "origin", branch, cancellationToken)
                .ConfigureAwait(false);

            Report(progress, GitHubSetupStage.VerifyingRemote, "Verifying remote…");
            var status = await _gitService.GetRepositoryStatusAsync(projectPath, cancellationToken)
                .ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(status.OriginUrl))
            {
                return GitHubSetupResult.Failure(
                    "Push finished but origin remote could not be verified.",
                    GitHubSetupStage.VerifyingRemote,
                    localGitSucceeded: true,
                    repositoryUrl: repositoryUrl,
                    syncStatus: "PushUnverified");
            }

            Report(progress, GitHubSetupStage.Completed, "GitHub setup completed.");
            return GitHubSetupResult.Success(repositoryUrl, branch, githubSucceeded: true);
        }
        catch (OperationCanceledException)
        {
            Report(progress, GitHubSetupStage.Cancelled, "GitHub setup was cancelled.");
            return GitHubSetupResult.Failure(
                "Cancelled.",
                GitHubSetupStage.Cancelled,
                localGitSucceeded,
                repositoryUrl,
                syncStatus: localGitSucceeded ? "LocalOnly" : "Cancelled");
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "GitHub setup failed for {Path}", projectPath);
            var stage = GuessFailedStage(ex.Message, options.EnableGitHub);
            Report(progress, GitHubSetupStage.Failed, ProcessLogRedactor.Redact(ex.Message));
            return GitHubSetupResult.Failure(
                ProcessLogRedactor.Redact(ex.Message),
                stage,
                localGitSucceeded,
                repositoryUrl,
                syncStatus: localGitSucceeded ? "GitHubFailed" : "Failed");
        }
    }

    private static GitHubSetupStage GuessFailedStage(string message, bool githubEnabled)
    {
        if (message.Contains("auth", StringComparison.OrdinalIgnoreCase))
        {
            return GitHubSetupStage.VerifyingAuthentication;
        }

        if (message.Contains("repo create", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("already exists", StringComparison.OrdinalIgnoreCase))
        {
            return GitHubSetupStage.CreatingGitHubRepository;
        }

        if (message.Contains("push", StringComparison.OrdinalIgnoreCase))
        {
            return GitHubSetupStage.PushingProject;
        }

        if (message.Contains("remote", StringComparison.OrdinalIgnoreCase))
        {
            return GitHubSetupStage.ConnectingRemote;
        }

        if (message.Contains("lfs", StringComparison.OrdinalIgnoreCase))
        {
            return GitHubSetupStage.ConfiguringGit;
        }

        return githubEnabled ? GitHubSetupStage.Failed : GitHubSetupStage.InitializingRepository;
    }

    private static GitHubSetupResult Fail(
        string error,
        GitHubSetupStage stage,
        bool localGitSucceeded = false) =>
        GitHubSetupResult.Failure(error, stage, localGitSucceeded);

    private static void EnsureLocalReadme(string projectPath, GitSetupOptions options)
    {
        var readmePath = Path.Combine(projectPath, "README.md");
        if (File.Exists(readmePath))
        {
            return;
        }

        var title = string.IsNullOrWhiteSpace(options.RepositoryName)
            ? Path.GetFileName(projectPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            : options.RepositoryName.Trim();
        var description = string.IsNullOrWhiteSpace(options.Description)
            ? string.Empty
            : options.Description.Trim() + Environment.NewLine + Environment.NewLine;

        File.WriteAllText(
            readmePath,
            $"# {title}{Environment.NewLine}{Environment.NewLine}{description}");
    }

    private static void Report(
        IProgress<GitHubSetupProgress>? progress,
        GitHubSetupStage stage,
        string message,
        string? logLine = null) =>
        progress?.Report(new GitHubSetupProgress
        {
            Stage = stage,
            Message = message,
            LogLine = logLine is null ? null : ProcessLogRedactor.Redact(logLine)
        });
}
