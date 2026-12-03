using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Git;

public sealed class GitService : IGitService
{
    private readonly IProcessRunner _processRunner;
    private readonly ILogger<GitService> _logger;
    private string? _gitPath;

    public GitService(IProcessRunner processRunner, ILogger<GitService> logger)
    {
        _processRunner = processRunner;
        _logger = logger;
    }

    public async Task<GitEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default)
    {
        var gitPath = ExecutableLocator.FindOnPath("git");
        if (gitPath is null)
        {
            return new GitEnvironmentInfo
            {
                IsInstalled = false,
                InstallGuidance =
                    "Git was not found. Install Git for Windows from https://git-scm.com/download/win and restart the application."
            };
        }

        _gitPath = gitPath;
        var versionResult = await RunGitAsync(["--version"], null, cancellationToken).ConfigureAwait(false);
        var userName = await TryGetConfigAsync("user.name", cancellationToken).ConfigureAwait(false);
        var userEmail = await TryGetConfigAsync("user.email", cancellationToken).ConfigureAwait(false);

        var lfs = await RunGitAsync(["lfs", "version"], null, cancellationToken).ConfigureAwait(false);

        return new GitEnvironmentInfo
        {
            IsInstalled = versionResult.Succeeded,
            ExecutablePath = gitPath,
            Version = versionResult.Succeeded ? versionResult.StandardOutput.Trim() : null,
            UserName = userName,
            UserEmail = userEmail,
            IsLfsInstalled = lfs.Succeeded,
            LfsVersion = lfs.Succeeded ? lfs.StandardOutput.Trim() : null,
            InstallGuidance = versionResult.Succeeded
                ? null
                : "Git was found but could not be executed. Reinstall Git and ensure it is on PATH."
        };
    }

    public async Task<bool> ValidateExecutableAsync(string? path, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return false;
        }

        _gitPath = path;
        var result = await RunGitAsync(["--version"], null, cancellationToken).ConfigureAwait(false);
        return result.Succeeded;
    }

    public async Task<GitRepositoryStatus> GetRepositoryStatusAsync(
        string projectPath,
        CancellationToken cancellationToken = default)
    {
        var inside = await RunGitAsync(
            ["rev-parse", "--is-inside-work-tree"],
            projectPath,
            cancellationToken).ConfigureAwait(false);

        if (!inside.Succeeded ||
            !inside.StandardOutput.Contains("true", StringComparison.OrdinalIgnoreCase))
        {
            return new GitRepositoryStatus { IsRepository = false };
        }

        var branch = await RunGitAsync(["rev-parse", "--abbrev-ref", "HEAD"], projectPath, cancellationToken)
            .ConfigureAwait(false);
        var status = await RunGitAsync(["status", "--porcelain"], projectPath, cancellationToken)
            .ConfigureAwait(false);
        var remotes = await RunGitAsync(["remote"], projectPath, cancellationToken).ConfigureAwait(false);
        var origin = await RunGitAsync(["remote", "get-url", "origin"], projectPath, cancellationToken)
            .ConfigureAwait(false);

        var remoteNames = remotes.Succeeded
            ? remotes.StandardOutput
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToArray()
            : [];

        return new GitRepositoryStatus
        {
            IsRepository = true,
            CurrentBranch = branch.Succeeded ? branch.StandardOutput.Trim() : null,
            HasUncommittedChanges = status.Succeeded && !string.IsNullOrWhiteSpace(status.StandardOutput),
            Remotes = remoteNames,
            OriginUrl = origin.Succeeded ? origin.StandardOutput.Trim() : null
        };
    }

    public async Task InitializeRepositoryAsync(
        string projectPath,
        string defaultBranch,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(projectPath);
        var status = await GetRepositoryStatusAsync(projectPath, cancellationToken).ConfigureAwait(false);
        if (status.IsRepository)
        {
            _logger.LogInformation("Git repository already exists at {Path}", projectPath);
            return;
        }

        var branch = string.IsNullOrWhiteSpace(defaultBranch) ? "main" : defaultBranch.Trim();
        var init = await RunGitAsync(["init", "-b", branch], projectPath, cancellationToken).ConfigureAwait(false);
        if (!init.Succeeded)
        {
            // Older Git may not support -b
            init = await RunGitAsync(["init"], projectPath, cancellationToken).ConfigureAwait(false);
            EnsureSuccess(init, "git init");
            var checkout = await RunGitAsync(["checkout", "-b", branch], projectPath, cancellationToken)
                .ConfigureAwait(false);
            if (!checkout.Succeeded)
            {
                await RunGitAsync(["branch", "-M", branch], projectPath, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public async Task ConfigureGitIdentityAsync(
        string projectPath,
        string? userName,
        string? userEmail,
        CancellationToken cancellationToken = default)
    {
        // Only set local identity when provided; never invent credentials.
        if (!string.IsNullOrWhiteSpace(userName))
        {
            EnsureSuccess(
                await RunGitAsync(["config", "user.name", userName.Trim()], projectPath, cancellationToken)
                    .ConfigureAwait(false),
                "git config user.name");
        }

        if (!string.IsNullOrWhiteSpace(userEmail))
        {
            EnsureSuccess(
                await RunGitAsync(["config", "user.email", userEmail.Trim()], projectPath, cancellationToken)
                    .ConfigureAwait(false),
                "git config user.email");
        }
    }

    public Task WriteUnityGitIgnoreAsync(
        string projectPath,
        GitIgnorePreset preset = GitIgnorePreset.UnityStandard,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.Combine(projectPath, ".gitignore");
        if (!File.Exists(path))
        {
            File.WriteAllText(path, UnityGitIgnoreGenerator.Generate(preset));
        }

        return Task.CompletedTask;
    }

    public async Task ConfigureGitLfsAsync(string projectPath, CancellationToken cancellationToken = default)
    {
        var env = await DetectEnvironmentAsync(cancellationToken).ConfigureAwait(false);
        if (!env.IsLfsInstalled)
        {
            throw new InvalidOperationException(
                "Git LFS is not installed. Install Git LFS from https://git-lfs.com/ or uncheck the LFS option.");
        }

        EnsureSuccess(
            await RunGitAsync(["lfs", "install", "--local"], projectPath, cancellationToken).ConfigureAwait(false),
            "git lfs install");

        var attributesPath = Path.Combine(projectPath, ".gitattributes");
        if (!File.Exists(attributesPath))
        {
            File.WriteAllText(attributesPath, UnityGitLfsAttributes.Generate());
        }
    }

    public async Task CreateInitialCommitAsync(
        string projectPath,
        string message,
        CancellationToken cancellationToken = default)
    {
        var status = await GetRepositoryStatusAsync(projectPath, cancellationToken).ConfigureAwait(false);
        if (!status.IsRepository)
        {
            throw new InvalidOperationException("Cannot commit because the folder is not a Git repository.");
        }

        // Idempotent: if there are no changes and HEAD exists, skip.
        var head = await RunGitAsync(["rev-parse", "--verify", "HEAD"], projectPath, cancellationToken)
            .ConfigureAwait(false);
        if (head.Succeeded && !status.HasUncommittedChanges)
        {
            _logger.LogInformation("Initial commit already present for {Path}", projectPath);
            return;
        }

        EnsureSuccess(
            await RunGitAsync(["add", "-A"], projectPath, cancellationToken).ConfigureAwait(false),
            "git add");

        var commit = await RunGitAsync(
            ["commit", "-m", string.IsNullOrWhiteSpace(message) ? "Initial commit" : message],
            projectPath,
            cancellationToken).ConfigureAwait(false);

        if (!commit.Succeeded)
        {
            // Nothing to commit is acceptable when HEAD already exists.
            if (head.Succeeded &&
                commit.StandardOutput.Contains("nothing to commit", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            EnsureSuccess(commit, "git commit");
        }
    }

    public async Task AddRemoteAsync(
        string projectPath,
        string name,
        string url,
        bool overwriteExisting,
        CancellationToken cancellationToken = default)
    {
        var status = await GetRepositoryStatusAsync(projectPath, cancellationToken).ConfigureAwait(false);
        var exists = status.Remotes.Any(r => string.Equals(r, name, StringComparison.OrdinalIgnoreCase));
        if (exists)
        {
            if (!overwriteExisting)
            {
                var existing = status.OriginUrl;
                if (!string.IsNullOrWhiteSpace(existing) &&
                    string.Equals(existing.TrimEnd('/'), url.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                throw new InvalidOperationException(
                    $"Remote '{name}' already exists. Confirm overwrite to replace it.");
            }

            EnsureSuccess(
                await RunGitAsync(["remote", "set-url", name, url], projectPath, cancellationToken)
                    .ConfigureAwait(false),
                "git remote set-url");
            return;
        }

        EnsureSuccess(
            await RunGitAsync(["remote", "add", name, url], projectPath, cancellationToken).ConfigureAwait(false),
            "git remote add");
    }

    public async Task PushAsync(
        string projectPath,
        string remoteName,
        string branch,
        CancellationToken cancellationToken = default)
    {
        EnsureSuccess(
            await RunGitAsync(
                ["push", "-u", remoteName, branch],
                projectPath,
                cancellationToken,
                TimeSpan.FromMinutes(10)).ConfigureAwait(false),
            "git push");
    }

    private async Task<string?> TryGetConfigAsync(string key, CancellationToken cancellationToken)
    {
        var result = await RunGitAsync(["config", "--get", key], null, cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? result.StandardOutput.Trim() : null;
    }

    private async Task<ProcessExecutionResult> RunGitAsync(
        IReadOnlyList<string> args,
        string? workingDirectory,
        CancellationToken cancellationToken,
        TimeSpan? timeout = null)
    {
        var git = _gitPath ?? ExecutableLocator.FindOnPath("git")
                  ?? throw new InvalidOperationException("Git executable was not found.");

        return await _processRunner.RunAsync(
            new ProcessStartRequest
            {
                FileName = git,
                Arguments = args,
                WorkingDirectory = workingDirectory,
                Timeout = timeout ?? TimeSpan.FromMinutes(2)
            },
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static void EnsureSuccess(ProcessExecutionResult result, string operation)
    {
        if (result.WasCancelled)
        {
            throw new OperationCanceledException($"{operation} was cancelled.");
        }

        if (result.TimedOut)
        {
            throw new TimeoutException($"{operation} timed out.");
        }

        if (!result.Succeeded)
        {
            var detail = string.IsNullOrWhiteSpace(result.StandardError)
                ? result.StandardOutput
                : result.StandardError;
            throw new InvalidOperationException(
                $"{operation} failed (exit {result.ExitCode}): {ProcessLogRedactor.Redact(detail).Trim()}");
        }
    }
}
