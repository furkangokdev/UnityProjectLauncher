using System.Text.Json;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Git;

public sealed class GitHubService : IGitHubService
{
    private readonly IProcessRunner _processRunner;
    private readonly IGitService _gitService;
    private readonly ILogger<GitHubService> _logger;
    private string? _ghPath;

    public GitHubService(
        IProcessRunner processRunner,
        IGitService gitService,
        ILogger<GitHubService> logger)
    {
        _processRunner = processRunner;
        _gitService = gitService;
        _logger = logger;
    }

    public async Task<GitHubEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default)
    {
        var ghPath = ExecutableLocator.FindOnPath("gh");
        if (ghPath is null)
        {
            return new GitHubEnvironmentInfo
            {
                IsCliInstalled = false,
                InstallGuidance =
                    "GitHub CLI (gh) was not found. Install it from https://cli.github.com/ and restart the application.",
                AuthGuidance = "After installing GitHub CLI, run 'gh auth login' or use Sign in with GitHub in this app."
            };
        }

        _ghPath = ghPath;
        var version = await RunGhAsync(["--version"], null, cancellationToken).ConfigureAwait(false);
        var user = await GetAuthenticatedUserAsync(cancellationToken).ConfigureAwait(false);

        return new GitHubEnvironmentInfo
        {
            IsCliInstalled = version.Succeeded,
            ExecutablePath = ghPath,
            Version = version.Succeeded
                ? version.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault()
                : null,
            IsAuthenticated = !string.IsNullOrWhiteSpace(user),
            AuthenticatedUser = user,
            InstallGuidance = version.Succeeded
                ? null
                : "GitHub CLI was found but could not be executed.",
            AuthGuidance = string.IsNullOrWhiteSpace(user)
                ? "Sign in with GitHub CLI using the browser login flow (gh auth login)."
                : null
        };
    }

    public async Task<string?> GetAuthenticatedUserAsync(CancellationToken cancellationToken = default)
    {
        var result = await RunGhAsync(
            ["api", "user", "--jq", ".login"],
            null,
            cancellationToken).ConfigureAwait(false);

        if (result.Succeeded && !string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            return result.StandardOutput.Trim();
        }

        // Fallback without jq for older gh versions
        var json = await RunGhAsync(["api", "user"], null, cancellationToken).ConfigureAwait(false);
        if (!json.Succeeded || string.IsNullOrWhiteSpace(json.StandardOutput))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json.StandardOutput);
            return document.RootElement.TryGetProperty("login", out var login)
                ? login.GetString()
                : null;
        }
        catch (JsonException ex)
        {
            _logger.LogDebug(ex, "Unable to parse GitHub user payload.");
            return null;
        }
    }

    public async Task<bool> LoginAsync(
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default)
    {
        // Official browser-based device/web flow via GitHub CLI. No tokens are stored by this app.
        var result = await RunGhAsync(
            ["auth", "login", "--web", "--git-protocol", "https"],
            null,
            cancellationToken,
            outputProgress,
            TimeSpan.FromMinutes(10)).ConfigureAwait(false);

        if (!result.Succeeded)
        {
            _logger.LogWarning("GitHub CLI login did not complete successfully.");
            return false;
        }

        var user = await GetAuthenticatedUserAsync(cancellationToken).ConfigureAwait(false);
        return !string.IsNullOrWhiteSpace(user);
    }

    public async Task<bool> CheckRepositoryAvailabilityAsync(
        string owner,
        string repositoryName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repositoryName))
        {
            return false;
        }

        var result = await RunGhAsync(
            ["api", $"repos/{owner}/{repositoryName}", "--silent"],
            null,
            cancellationToken).ConfigureAwait(false);

        // Available when the API returns not found (non-zero). Exists when succeeded.
        return !result.Succeeded;
    }

    public async Task<string> CreateRepositoryAsync(
        GitSetupOptions options,
        CancellationToken cancellationToken = default)
    {
        if (!RepositoryNameValidator.IsValid(options.RepositoryName, out var error))
        {
            throw new InvalidOperationException(error);
        }

        var user = await GetAuthenticatedUserAsync(cancellationToken).ConfigureAwait(false)
                   ?? throw new InvalidOperationException("GitHub authentication is required.");

        var available = await CheckRepositoryAvailabilityAsync(user, options.RepositoryName, cancellationToken)
            .ConfigureAwait(false);
        if (!available)
        {
            // Idempotent: if repo already exists, return its URL instead of recreating.
            var existing = await RunGhAsync(
                ["repo", "view", $"{user}/{options.RepositoryName}", "--json", "url", "--jq", ".url"],
                null,
                cancellationToken).ConfigureAwait(false);
            if (existing.Succeeded && !string.IsNullOrWhiteSpace(existing.StandardOutput))
            {
                return existing.StandardOutput.Trim();
            }

            throw new InvalidOperationException(
                $"A GitHub repository named '{options.RepositoryName}' already exists for '{user}'.");
        }

        var args = new List<string>
        {
            "repo",
            "create",
            options.RepositoryName,
            options.Visibility == GitHubVisibility.Private ? "--private" : "--public"
        };

        if (!string.IsNullOrWhiteSpace(options.Description))
        {
            args.Add("--description");
            args.Add(options.Description.Trim());
        }

        // Do not use --add-readme here when we push an existing local project; it conflicts with non-empty history.
        // InitializeWithReadme is honored only when local git README generation already handled content.

        var create = await RunGhAsync(args, null, cancellationToken, timeout: TimeSpan.FromMinutes(3))
            .ConfigureAwait(false);
        EnsureSuccess(create, "gh repo create");

        var urlResult = await RunGhAsync(
            ["repo", "view", $"{user}/{options.RepositoryName}", "--json", "url", "--jq", ".url"],
            null,
            cancellationToken).ConfigureAwait(false);

        if (urlResult.Succeeded && !string.IsNullOrWhiteSpace(urlResult.StandardOutput))
        {
            return urlResult.StandardOutput.Trim();
        }

        return $"https://github.com/{user}/{options.RepositoryName}";
    }

    public Task PushRepositoryAsync(
        string projectPath,
        string remoteName,
        string branch,
        CancellationToken cancellationToken = default) =>
        _gitService.PushAsync(projectPath, remoteName, branch, cancellationToken);

    private async Task<ProcessExecutionResult> RunGhAsync(
        IReadOnlyList<string> args,
        string? workingDirectory,
        CancellationToken cancellationToken,
        IProgress<string>? outputProgress = null,
        TimeSpan? timeout = null)
    {
        var gh = _ghPath ?? ExecutableLocator.FindOnPath("gh")
                 ?? throw new InvalidOperationException("GitHub CLI (gh) was not found.");

        var redactingProgress = outputProgress is null
            ? null
            : new Progress<string>(line => outputProgress.Report(ProcessLogRedactor.Redact(line)));

        return await _processRunner.RunAsync(
            new ProcessStartRequest
            {
                FileName = gh,
                Arguments = args,
                WorkingDirectory = workingDirectory,
                Timeout = timeout ?? TimeSpan.FromMinutes(2)
            },
            redactingProgress,
            cancellationToken).ConfigureAwait(false);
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
