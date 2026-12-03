using System.Text.Json;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Git;

public sealed class GitHubService : IGitHubService
{
    private static readonly string[] LoginArguments =
    [
        "auth",
        "login",
        "--hostname",
        "github.com",
        "--git-protocol",
        "https",
        "--web"
    ];

    private readonly IProcessRunner _processRunner;
    private readonly IGitService _gitService;
    private readonly IUriLauncher _uriLauncher;
    private readonly ILogger<GitHubService> _logger;
    private string? _ghPath;

    public GitHubService(
        IProcessRunner processRunner,
        IGitService gitService,
        IUriLauncher uriLauncher,
        ILogger<GitHubService> logger)
    {
        _processRunner = processRunner;
        _gitService = gitService;
        _uriLauncher = uriLauncher;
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

    public async Task<GitHubLoginResult> LoginAsync(
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default)
    {
        var gh = _ghPath ?? ExecutableLocator.FindOnPath("gh");
        if (gh is null)
        {
            const string missing =
                "GitHub CLI (gh) was not found. Install it from https://cli.github.com/ and restart the application.";
            outputProgress?.Report(missing);
            return GitHubLoginResult.Failed(missing);
        }

        _ghPath = gh;

        outputProgress?.Report(
            "Starting GitHub browser authentication. Complete sign-in in your browser when it opens.");

        var authState = new AuthFlowState(_uriLauncher, outputProgress);

        ProcessExecutionResult result;
        try
        {
            // Official browser-based device/web flow via GitHub CLI. Credentials stay in gh's secure store.
            // Redirect stdin and send newlines so interactive "Press Enter to open browser" prompts can proceed.
            // With redirected stdout/stderr, gh often runs non-interactively and only prints the URL —
            // AuthFlowState opens that URL via the OS default browser.
            result = await RunGhAsync(
                LoginArguments,
                null,
                cancellationToken,
                authState,
                TimeSpan.FromMinutes(10),
                redirectStandardInput: true,
                standardInputText: "\n\n",
                closeStandardInputAfterWrite: false).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return GitHubLoginResult.Cancelled();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "GitHub CLI login failed unexpectedly.");
            return GitHubLoginResult.Failed(
                "GitHub sign-in failed unexpectedly. Ensure GitHub CLI is installed and try again.",
                authState.DeviceCode,
                authState.VerificationUrl);
        }

        authState.Ingest(result.StandardOutput);
        authState.Ingest(result.StandardError);
        authState.TryLaunchBrowser();

        if (result.WasCancelled || cancellationToken.IsCancellationRequested)
        {
            return GitHubLoginResult.Cancelled();
        }

        if (result.TimedOut)
        {
            return GitHubLoginResult.Failed(
                "GitHub sign-in timed out. Complete the browser flow sooner or try again.",
                authState.DeviceCode,
                authState.VerificationUrl);
        }

        if (!result.Succeeded)
        {
            var message = FormatGhFailureMessage(
                "GitHub sign-in",
                result,
                fallback: "GitHub CLI login did not complete successfully. Try Sign in with GitHub again.");

            _logger.LogWarning("GitHub CLI login did not complete successfully (exit {ExitCode}).", result.ExitCode);
            return authState.ToResult(succeeded: false, errorMessage: message);
        }

        if (!await IsAuthStatusHealthyAsync(cancellationToken).ConfigureAwait(false))
        {
            return authState.ToResult(
                succeeded: false,
                errorMessage: "GitHub CLI reported login completion, but authentication status could not be verified.");
        }

        var user = await GetAuthenticatedUserAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(user))
        {
            return authState.ToResult(
                succeeded: false,
                errorMessage: "Authentication finished, but the GitHub username could not be retrieved.");
        }

        outputProgress?.Report($"Signed in as {user}");
        return authState.ToResult(succeeded: true, authenticatedUser: user);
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

    private async Task<bool> IsAuthStatusHealthyAsync(CancellationToken cancellationToken)
    {
        var status = await RunGhAsync(
            ["auth", "status", "--hostname", "github.com"],
            null,
            cancellationToken).ConfigureAwait(false);

        return status.Succeeded;
    }

    private async Task<ProcessExecutionResult> RunGhAsync(
        IReadOnlyList<string> args,
        string? workingDirectory,
        CancellationToken cancellationToken,
        IProgress<string>? outputProgress = null,
        TimeSpan? timeout = null,
        bool redirectStandardInput = false,
        string? standardInputText = null,
        bool closeStandardInputAfterWrite = true)
    {
        var gh = _ghPath ?? ExecutableLocator.FindOnPath("gh");
        if (gh is null)
        {
            return new ProcessExecutionResult
            {
                ExitCode = -1,
                StandardOutput = string.Empty,
                StandardError = "GitHub CLI (gh) was not found.",
                TimedOut = false,
                WasCancelled = false
            };
        }

        _ghPath = gh;

        var redactingProgress = outputProgress is null
            ? null
            : new Progress<string>(line => outputProgress.Report(ProcessLogRedactor.Redact(line)));

        return await _processRunner.RunAsync(
            new ProcessStartRequest
            {
                FileName = gh,
                Arguments = args,
                WorkingDirectory = workingDirectory,
                Timeout = timeout ?? TimeSpan.FromMinutes(2),
                RedirectStandardInput = redirectStandardInput,
                StandardInputText = standardInputText,
                CloseStandardInputAfterWrite = closeStandardInputAfterWrite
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
            throw new InvalidOperationException(FormatGhFailureMessage(operation, result));
        }
    }

    internal static string FormatGhFailureMessage(
        string operation,
        ProcessExecutionResult result,
        string? fallback = null)
    {
        if (result.ExitCode == 4)
        {
            return $"{operation} requires a GitHub sign-in. Use Sign in with GitHub, complete the browser flow, then retry.";
        }

        var detail = string.IsNullOrWhiteSpace(result.StandardError)
            ? result.StandardOutput
            : result.StandardError;
        detail = ProcessLogRedactor.Redact(detail).Trim();

        if (string.IsNullOrWhiteSpace(detail))
        {
            return fallback ?? $"{operation} failed (exit {result.ExitCode}).";
        }

        return $"{operation} failed (exit {result.ExitCode}): {detail}";
    }

    private sealed class AuthFlowState : IProgress<string>
    {
        private readonly IUriLauncher _uriLauncher;
        private readonly IProgress<string>? _outputProgress;
        private readonly object _gate = new();
        private string? _deviceCode;
        private string? _verificationUrl;
        private bool _browserLaunchAttempted;
        private bool _browserLaunchSucceeded;

        public AuthFlowState(IUriLauncher uriLauncher, IProgress<string>? outputProgress)
        {
            _uriLauncher = uriLauncher;
            _outputProgress = outputProgress;
        }

        public string? DeviceCode
        {
            get
            {
                lock (_gate)
                {
                    return _deviceCode;
                }
            }
        }

        public string? VerificationUrl
        {
            get
            {
                lock (_gate)
                {
                    return _verificationUrl;
                }
            }
        }

        public void Report(string value)
        {
            _outputProgress?.Report(value);
            Ingest(value);
            TryLaunchBrowser();
        }

        public void Ingest(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                if (GitHubAuthOutputParser.TryParseDeviceCode(line, out var code))
                {
                    lock (_gate)
                    {
                        if (_deviceCode is null)
                        {
                            _deviceCode = code;
                            _outputProgress?.Report($"One-time code: {code}");
                        }
                    }
                }

                if (GitHubAuthOutputParser.TryParseVerificationUrl(line, out var url))
                {
                    lock (_gate)
                    {
                        if (_verificationUrl is null)
                        {
                            _verificationUrl = url;
                            _outputProgress?.Report($"Verification URL: {url}");
                        }
                    }
                }
            }
        }

        public void TryLaunchBrowser()
        {
            string? url;
            lock (_gate)
            {
                if (_browserLaunchAttempted || string.IsNullOrWhiteSpace(_verificationUrl))
                {
                    return;
                }

                _browserLaunchAttempted = true;
                url = _verificationUrl;
            }

            var opened = _uriLauncher.TryOpen(url!, out var browserError);
            lock (_gate)
            {
                _browserLaunchSucceeded = opened;
            }

            _outputProgress?.Report(
                opened
                    ? "Opened the GitHub verification page in your default browser."
                    : browserError
                      ?? "Unable to open the default browser. Open the verification URL manually.");
        }

        public GitHubLoginResult ToResult(
            bool succeeded,
            string? authenticatedUser = null,
            string? errorMessage = null)
        {
            lock (_gate)
            {
                return new GitHubLoginResult
                {
                    Succeeded = succeeded,
                    AuthenticatedUser = authenticatedUser,
                    ErrorMessage = errorMessage,
                    DeviceCode = _deviceCode,
                    VerificationUrl = _verificationUrl,
                    BrowserLaunchAttempted = _browserLaunchAttempted,
                    BrowserLaunchSucceeded = _browserLaunchSucceeded
                };
            }
        }
    }
}
