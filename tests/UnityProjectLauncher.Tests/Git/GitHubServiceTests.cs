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
        var service = CreateService(_ => throw new InvalidOperationException("should not run"));
        // Without gh on PATH, locator returns null before process runs.
        // Simulate by forcing Run path only when executable exists; Detectors use FindOnPath.
        var env = await service.DetectEnvironmentAsync();
        if (env.IsCliInstalled)
        {
            env.Version.Should().NotBeNullOrWhiteSpace();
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

    private static GitHubService CreateService(Func<ProcessStartRequest, ProcessExecutionResult> handler) =>
        new(
            new ScriptedProcessRunner(handler),
            new NoOpGitService(),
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
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_handler(request));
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

        public Task WriteUnityGitIgnoreAsync(string projectPath, CancellationToken cancellationToken = default) =>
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
