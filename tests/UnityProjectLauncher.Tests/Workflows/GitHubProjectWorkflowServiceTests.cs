using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Infrastructure.Workflows;

namespace UnityProjectLauncher.Tests.Workflows;

public sealed class GitHubProjectWorkflowServiceTests
{
    [Fact]
    public async Task RunGitHubFirstWorkflowAsync_WhenCliMissing_FailsEarly()
    {
        var service = CreateService(
            auth: new FakeAuth
            {
                Environment = new GitHubEnvironmentInfo
                {
                    IsCliInstalled = false,
                    InstallGuidance = "Install gh"
                }
            });

        var result = await service.RunGitHubFirstWorkflowAsync(new GitHubWorkflowOptions
        {
            SourceKind = GitHubWorkflowSourceKind.RepositoryUrl,
            SourceRepositoryUrl = "octocat/demo",
            LocalParentFolder = Path.GetTempPath(),
            LocalFolderName = "demo"
        });

        result.Succeeded.Should().BeFalse();
        result.FinalStage.Should().Be(GitHubWorkflowStage.CheckingGitHubCli);
        result.ErrorMessage.Should().Contain("Install gh");
    }

    [Fact]
    public async Task RunGitHubFirstWorkflowAsync_WhenCloneFails_PreservesFailure()
    {
        var path = Path.Combine(Path.GetTempPath(), $"upl-wf-{Guid.NewGuid():N}");
        var clone = new FakeClone { ThrowOnClone = new InvalidOperationException("git clone failed") };
        var service = CreateService(clone: clone);

        var result = await service.RunGitHubFirstWorkflowAsync(new GitHubWorkflowOptions
        {
            SourceKind = GitHubWorkflowSourceKind.RepositoryUrl,
            SourceRepositoryUrl = "https://github.com/octocat/demo",
            LocalParentFolder = Path.GetDirectoryName(path)!,
            LocalFolderName = Path.GetFileName(path)!
        });

        result.Succeeded.Should().BeFalse();
        result.FinalStage.Should().Be(GitHubWorkflowStage.CloningRepository);
        result.ErrorMessage.Should().Contain("clone");
        clone.CloneCalled.Should().BeTrue();
    }

    [Fact]
    public async Task RunGitHubFirstWorkflowAsync_SupportsCancellation()
    {
        var path = Path.Combine(Path.GetTempPath(), $"upl-wf-{Guid.NewGuid():N}");
        var clone = new FakeClone { ThrowOnClone = new OperationCanceledException() };
        var service = CreateService(clone: clone);

        var result = await service.RunGitHubFirstWorkflowAsync(new GitHubWorkflowOptions
        {
            SourceKind = GitHubWorkflowSourceKind.RepositoryUrl,
            SourceRepositoryUrl = "octocat/demo",
            LocalParentFolder = Path.GetDirectoryName(path)!,
            LocalFolderName = Path.GetFileName(path)!
        });

        result.FinalStage.Should().Be(GitHubWorkflowStage.Cancelled);
        result.Succeeded.Should().BeFalse();
    }

    [Fact]
    public async Task RunGitHubFirstWorkflowAsync_TemplateConflictWithoutReuse_Fails()
    {
        var path = Path.Combine(Path.GetTempPath(), $"upl-wf-{Guid.NewGuid():N}");
        var templates = new FakeTemplates
        {
            ThrowOnCreate = new InvalidOperationException("A GitHub repository named 'demo' already exists for 'octocat'.")
        };
        var service = CreateService(templates: templates);

        var result = await service.RunGitHubFirstWorkflowAsync(new GitHubWorkflowOptions
        {
            SourceKind = GitHubWorkflowSourceKind.TemplateRepository,
            TemplateFullName = "org/template",
            RepositoryName = "demo",
            DestinationOwner = "octocat",
            LocalParentFolder = Path.GetDirectoryName(path)!,
            LocalFolderName = Path.GetFileName(path)!,
            AllowReuseExistingDestinationRepository = false
        });

        result.Succeeded.Should().BeFalse();
        result.FinalStage.Should().Be(GitHubWorkflowStage.CreatingRepositoryFromTemplate);
        result.ErrorMessage.Should().Contain("already exists");
    }

    private static GitHubProjectWorkflowService CreateService(
        FakeAuth? auth = null,
        FakeRepos? repos = null,
        FakeTemplates? templates = null,
        FakeClone? clone = null) =>
        new(
            auth ?? new FakeAuth(),
            repos ?? new FakeRepos(),
            templates ?? new FakeTemplates(),
            clone ?? new FakeClone(),
            new FakeDetection(),
            new FakeHistory(),
            new FakeGit(),
            NullLogger<GitHubProjectWorkflowService>.Instance);

    private sealed class FakeAuth : IGitHubAuthenticationService
    {
        public GitHubEnvironmentInfo Environment { get; set; } = new()
        {
            IsCliInstalled = true,
            IsAuthenticated = true,
            AuthenticatedUser = "octocat"
        };

        public Task<GitHubEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Environment);

        public Task<string?> GetAuthenticatedUserAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Environment.AuthenticatedUser);

        public Task<GitHubLoginResult> LoginAsync(
            IProgress<string>? outputProgress = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(GitHubLoginResult.Success(Environment.AuthenticatedUser ?? "octocat"));
    }

    private sealed class FakeRepos : IGitHubRepositoryService
    {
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
            Task.FromResult<GitHubRepositoryInfo?>(new GitHubRepositoryInfo
            {
                Name = name,
                Owner = owner,
                FullName = $"{owner}/{name}",
                Url = $"https://github.com/{owner}/{name}",
                IsPrivate = true
            });

        public Task<bool> CheckRepositoryAvailabilityAsync(
            string owner,
            string repositoryName,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class FakeTemplates : IGitHubTemplateService
    {
        public Exception? ThrowOnCreate { get; set; }

        public Task<IReadOnlyList<GitHubRepositoryInfo>> ListTemplateRepositoriesAsync(
            string? search = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<GitHubRepositoryInfo>>([]);

        public Task<string> CreateRepositoryFromTemplateAsync(
            string templateFullName,
            GitSetupOptions destination,
            CancellationToken cancellationToken = default)
        {
            if (ThrowOnCreate is not null)
            {
                throw ThrowOnCreate;
            }

            return Task.FromResult($"https://github.com/octocat/{destination.RepositoryName}");
        }
    }

    private sealed class FakeClone : IRepositoryCloneService
    {
        public bool CloneCalled { get; private set; }
        public Exception? ThrowOnClone { get; set; }

        public Task CloneAsync(
            string repositoryUrl,
            string destinationPath,
            IProgress<string>? outputProgress = null,
            CancellationToken cancellationToken = default)
        {
            CloneCalled = true;
            if (ThrowOnClone is not null)
            {
                throw ThrowOnClone;
            }

            Directory.CreateDirectory(destinationPath);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeDetection : IProjectDetectionService
    {
        public UnityProjectDetectionResult DetectUnityProject(string projectPath) =>
            new()
            {
                IsUnityProject = false,
                Warning = "not unity",
                ProjectRootPath = projectPath
            };

        public Task<string?> FindMatchingEditorPathAsync(
            string? requiredUnityVersion,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>(null);
    }

    private sealed class FakeHistory : IProjectHistoryService
    {
        public IReadOnlyList<ProjectHistoryEntry> Entries { get; } = [];

        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task AddAsync(ProjectHistoryEntry entry, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task UpdateAsync(ProjectHistoryEntry entry, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeGit : IGitService
    {
        public Task<GitEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new GitEnvironmentInfo { IsInstalled = true, Version = "git" });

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
