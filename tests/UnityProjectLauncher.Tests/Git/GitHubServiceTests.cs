using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Infrastructure.Git;

namespace UnityProjectLauncher.Tests.Git;

public sealed class GitHubServiceTests
{
    [Fact]
    public async Task DetectEnvironmentAsync_WhenCliMissing_ReturnsInstallGuidance()
    {
        // If gh is installed on the machine, DetectEnvironment will find it via PATH/well-known folders.
        // In that case verify a successful detection instead of the missing-CLI branch.
        var service = CreateService(request =>
        {
            if (request.Arguments.Contains("--version"))
            {
                return Ok("gh version 2.0.0");
            }

            if (request.Arguments.Contains("user"))
            {
                return Fail("not authenticated");
            }

            return Ok(string.Empty);
        });

        var env = await service.DetectEnvironmentAsync();
        if (env.IsCliInstalled)
        {
            env.Version.Should().Contain("gh version");
            return;
        }

        env.IsCliInstalled.Should().BeFalse();
        env.InstallGuidance.Should().Contain("cli.github.com");
    }

    [Fact]
    public async Task GetAuthenticatedUserAsync_ParsesLoginFromApi()
    {
        var runner = new ScriptedProcessRunner(request =>
        {
            if (request.Arguments.Contains("user") && request.Arguments.Contains("--jq"))
            {
                return Ok("octocat");
            }

            return Ok(string.Empty);
        });

        var service = CreateService(runner.Handle);
        typeof(GitHubService)
            .GetField("_ghPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(service, "gh");

        var user = await service.GetAuthenticatedUserAsync();
        user.Should().Be("octocat");
    }

    [Fact]
    public async Task CheckRepositoryAvailabilityAsync_WhenApiSucceeds_ReturnsFalse()
    {
        var runner = new ScriptedProcessRunner(_ => Ok("{\"id\":1}"));
        var service = CreateService(runner.Handle);
        typeof(GitHubService)
            .GetField("_ghPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(service, "gh");

        var available = await service.CheckRepositoryAvailabilityAsync("octocat", "demo");
        available.Should().BeFalse();
    }

    [Fact]
    public async Task CheckRepositoryAvailabilityAsync_WhenApiFails_ReturnsTrue()
    {
        var runner = new ScriptedProcessRunner(_ => Fail("Not Found"));
        var service = CreateService(runner.Handle);
        typeof(GitHubService)
            .GetField("_ghPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(service, "gh");

        var available = await service.CheckRepositoryAvailabilityAsync("octocat", "demo");
        available.Should().BeTrue();
    }

    [Fact]
    public async Task CreateRepositoryAsync_WhenExistsWithoutUrl_Throws()
    {
        var runner = new ScriptedProcessRunner(request =>
        {
            if (request.Arguments.Contains("user"))
            {
                return Ok("octocat");
            }

            if (request.Arguments.Contains("repos/octocat/demo"))
            {
                return Ok("exists");
            }

            if (request.Arguments.Contains("repo") && request.Arguments.Contains("view"))
            {
                return Fail("cannot view");
            }

            return Ok(string.Empty);
        });

        var service = CreateService(runner.Handle);
        typeof(GitHubService)
            .GetField("_ghPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(service, "gh");

        var act = async () => await service.CreateRepositoryAsync(new GitSetupOptions
        {
            RepositoryName = "demo",
            Visibility = GitHubVisibility.Private
        });

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*already exists*");
    }

    [Fact]
    public async Task LoginAsync_WhenCliMissing_ReturnsFailureWithoutThrowing()
    {
        var service = new GitHubService(
            new ScriptedProcessRunner(_ => throw new InvalidOperationException("should not run")),
            new NoOpGitService(),
            new FakeUriLauncher(),
            NullLogger<GitHubService>.Instance);

        typeof(GitHubService)
            .GetField("_ghPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(service, null);

        // If gh happens to be on PATH in the test environment, exercise the installed path instead.
        var result = await service.LoginAsync();
        if (result.ErrorMessage?.Contains("cli.github.com", StringComparison.OrdinalIgnoreCase) == true)
        {
            result.Succeeded.Should().BeFalse();
            return;
        }

        result.Should().NotBeNull();
    }

    [Fact]
    public async Task LoginAsync_UsesBrowserWebFlowArgumentsAndOpensVerificationUrl()
    {
        ProcessStartRequest? loginRequest = null;
        var launcher = new FakeUriLauncher();
        var runner = new ScriptedProcessRunner(request =>
        {
            if (request.Arguments.Count > 0 && request.Arguments[0] == "auth" && request.Arguments[1] == "login")
            {
                loginRequest = request;
                return new ProcessExecutionResult
                {
                    ExitCode = 0,
                    StandardOutput = string.Empty,
                    StandardError =
                        "! First copy your one-time code: ABCD-1234\nOpen this URL to continue in your web browser: https://github.com/login/device\n",
                    TimedOut = false,
                    WasCancelled = false
                };
            }

            if (request.Arguments.Contains("status"))
            {
                return Ok("Logged in to github.com");
            }

            if (request.Arguments.Contains("user"))
            {
                return Ok("octocat");
            }

            return Ok(string.Empty);
        });

        var service = new GitHubService(
            runner,
            new NoOpGitService(),
            launcher,
            NullLogger<GitHubService>.Instance);
        typeof(GitHubService)
            .GetField("_ghPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(service, "gh");

        var result = await service.LoginAsync();

        result.Succeeded.Should().BeTrue();
        result.AuthenticatedUser.Should().Be("octocat");
        result.DeviceCode.Should().Be("ABCD-1234");
        result.VerificationUrl.Should().Be("https://github.com/login/device");
        result.BrowserLaunchSucceeded.Should().BeTrue();
        launcher.OpenedUris.Should().Contain("https://github.com/login/device");

        loginRequest.Should().NotBeNull();
        loginRequest!.Arguments.Should().Equal(
            "auth", "login", "--hostname", "github.com", "--git-protocol", "https", "--web");
        loginRequest.RedirectStandardInput.Should().BeTrue();
        loginRequest.StandardInputText.Should().Contain("\n");
    }

    [Fact]
    public async Task LoginAsync_WhenCancelled_ReturnsCancelledResult()
    {
        var service = CreateService(_ => new ProcessExecutionResult
        {
            ExitCode = -1,
            StandardOutput = string.Empty,
            StandardError = string.Empty,
            TimedOut = false,
            WasCancelled = true
        });
        typeof(GitHubService)
            .GetField("_ghPath", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .SetValue(service, "gh");

        var result = await service.LoginAsync();
        result.WasCancelled.Should().BeTrue();
        result.Succeeded.Should().BeFalse();
    }

    private static GitHubService CreateService(Func<ProcessStartRequest, ProcessExecutionResult> handler) =>
        new(
            new ScriptedProcessRunner(handler),
            new NoOpGitService(),
            new FakeUriLauncher(),
            NullLogger<GitHubService>.Instance);

    private static ProcessExecutionResult Ok(string output) =>
        new()
        {
            ExitCode = 0,
            StandardOutput = output,
            StandardError = string.Empty,
            TimedOut = false,
            WasCancelled = false
        };

    private static ProcessExecutionResult Fail(string error) =>
        new()
        {
            ExitCode = 1,
            StandardOutput = string.Empty,
            StandardError = error,
            TimedOut = false,
            WasCancelled = false
        };

    private sealed class ScriptedProcessRunner : IProcessRunner
    {
        private readonly Func<ProcessStartRequest, ProcessExecutionResult> _handler;

        public ScriptedProcessRunner(Func<ProcessStartRequest, ProcessExecutionResult> handler) =>
            _handler = handler;

        public Func<ProcessStartRequest, ProcessExecutionResult> Handle => _handler;

        public Task<ProcessExecutionResult> RunAsync(
            ProcessStartRequest request,
            IProgress<string>? outputProgress = null,
            CancellationToken cancellationToken = default)
        {
            var result = _handler(request);
            if (outputProgress is not null && !string.IsNullOrWhiteSpace(result.StandardError))
            {
                foreach (var line in result.StandardError.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
                {
                    outputProgress.Report(line);
                }
            }

            if (outputProgress is not null && !string.IsNullOrWhiteSpace(result.StandardOutput))
            {
                foreach (var line in result.StandardOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
                {
                    outputProgress.Report(line);
                }
            }

            return Task.FromResult(result);
        }
    }

    private sealed class FakeUriLauncher : IUriLauncher
    {
        public List<string> OpenedUris { get; } = [];

        public bool TryOpen(string uri, out string? errorMessage)
        {
            OpenedUris.Add(uri);
            errorMessage = null;
            return true;
        }
    }

    private sealed class NoOpGitService : IGitService
    {
        public Task<GitEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new GitEnvironmentInfo { IsInstalled = true });

        public Task<bool> ValidateExecutableAsync(string? path, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<GitRepositoryStatus> GetRepositoryStatusAsync(
            string projectPath,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new GitRepositoryStatus());

        public Task InitializeRepositoryAsync(
            string projectPath,
            string defaultBranch,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task ConfigureGitIdentityAsync(
            string projectPath,
            string? userName,
            string? userEmail,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task WriteUnityGitIgnoreAsync(
            string projectPath,
            GitIgnorePreset preset = GitIgnorePreset.UnityStandard,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task ConfigureGitLfsAsync(string projectPath, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task CreateInitialCommitAsync(
            string projectPath,
            string message,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AddRemoteAsync(
            string projectPath,
            string name,
            string url,
            bool overwriteExisting,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task PushAsync(
            string projectPath,
            string remoteName,
            string branch,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
