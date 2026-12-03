using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Infrastructure.Git;

namespace UnityProjectLauncher.Tests.Git;

public sealed class GitHubTemplateServiceTests
{
    [Fact]
    public async Task CreateRepositoryFromTemplateAsync_WhenNameInvalid_Throws()
    {
        var service = new GitHubTemplateService(
            new ScriptedProcessRunner(_ => Ok("[]")),
            new FakeRepos(),
            new FakeGitHub(),
            NullLogger<GitHubTemplateService>.Instance);

        var act = async () => await service.CreateRepositoryFromTemplateAsync(
            "org/template",
            new GitSetupOptions { RepositoryName = "bad name" });

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*letters*");
    }

    [Fact]
    public async Task CreateRepositoryFromTemplateAsync_WhenExistsWithoutReuse_Throws()
    {
        var repos = new FakeRepos { Available = false };
        var service = new GitHubTemplateService(
            new ScriptedProcessRunner(_ => Ok("{}")),
            repos,
            new FakeGitHub { User = "octocat" },
            NullLogger<GitHubTemplateService>.Instance);

        var act = async () => await service.CreateRepositoryFromTemplateAsync(
            "org/template",
            new GitSetupOptions
            {
                RepositoryName = "demo",
                ConfirmOverwriteRemote = false
            });

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*already exists*");
    }

    [Fact]
    public async Task CreateRepositoryFromTemplateAsync_WhenExistsWithReuse_ReturnsExistingUrl()
    {
        var repos = new FakeRepos
        {
            Available = false,
            Existing = new GitHubRepositoryInfo
            {
                Name = "demo",
                Owner = "octocat",
                FullName = "octocat/demo",
                Url = "https://github.com/octocat/demo",
                IsPrivate = true
            }
        };

        var service = new GitHubTemplateService(
            new ScriptedProcessRunner(_ => Ok("{}")),
            repos,
            new FakeGitHub { User = "octocat" },
            NullLogger<GitHubTemplateService>.Instance);

        var url = await service.CreateRepositoryFromTemplateAsync(
            "org/template",
            new GitSetupOptions
            {
                RepositoryName = "demo",
                ConfirmOverwriteRemote = true
            });

        url.Should().Be("https://github.com/octocat/demo");
    }

    [Fact]
    public void ParseRepositoryList_ReadsTemplateFlag()
    {
        const string json = """
            [
              {
                "name": "tpl",
                "description": "Template",
                "url": "https://github.com/acme/tpl",
                "isPrivate": false,
                "isTemplate": true,
                "owner": { "login": "acme" },
                "visibility": "PUBLIC"
              }
            ]
            """;

        var repos = GitHubRepositoryService.ParseRepositoryList(json);
        repos.Should().ContainSingle();
        repos[0].IsTemplate.Should().BeTrue();
        repos[0].FullName.Should().Be("acme/tpl");
    }

    private static ProcessExecutionResult Ok(string output) =>
        new()
        {
            ExitCode = 0,
            StandardOutput = output,
            StandardError = string.Empty,
            TimedOut = false,
            WasCancelled = false
        };

    private sealed class ScriptedProcessRunner : IProcessRunner
    {
        private readonly Func<ProcessStartRequest, ProcessExecutionResult> _handler;

        public ScriptedProcessRunner(Func<ProcessStartRequest, ProcessExecutionResult> handler) =>
            _handler = handler;

        public Task<ProcessExecutionResult> RunAsync(
            ProcessStartRequest request,
            IProgress<string>? outputProgress = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_handler(request));
    }

    private sealed class FakeRepos : IGitHubRepositoryService
    {
        public bool Available { get; set; } = true;
        public GitHubRepositoryInfo? Existing { get; set; }

        public Task<string?> GetReadmePreviewAsync(
            string fullName,
            int maxLines = 40,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>("# Preview");

        public Task<IReadOnlyList<GitHubRepositoryInfo>> ListRepositoriesAsync(
            string? search = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<GitHubRepositoryInfo>>([]);

        public Task<IReadOnlyList<string>> ListOwnerLoginsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(["octocat"]);

        public Task<GitHubRepositoryInfo?> GetRepositoryAsync(
            string owner,
            string name,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Existing);

        public Task<bool> CheckRepositoryAvailabilityAsync(
            string owner,
            string repositoryName,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Available);
    }

    private sealed class FakeGitHub : IGitHubService
    {
        public string? User { get; set; }

        public Task<GitHubEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new GitHubEnvironmentInfo { IsCliInstalled = true, IsAuthenticated = true, AuthenticatedUser = User });

        public Task<string?> GetAuthenticatedUserAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(User);

        public Task<GitHubLoginResult> LoginAsync(
            IProgress<string>? outputProgress = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(GitHubLoginResult.Success(User ?? "octocat"));

        public Task<bool> CheckRepositoryAvailabilityAsync(
            string owner,
            string repositoryName,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<string> CreateRepositoryAsync(
            GitSetupOptions options,
            CancellationToken cancellationToken = default) =>
            Task.FromResult("https://github.com/test/repo");

        public Task PushRepositoryAsync(
            string projectPath,
            string remoteName,
            string branch,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
