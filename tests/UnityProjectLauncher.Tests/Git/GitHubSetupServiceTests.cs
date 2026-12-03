using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Infrastructure.Git;

namespace UnityProjectLauncher.Tests.Git;

public sealed class GitHubSetupServiceTests
{
    [Fact]
    public async Task SetupAsync_WhenGitMissing_FailsWithoutTouchingProject()
    {
        var git = new FakeGitService
        {
            Environment = new GitEnvironmentInfo
            {
                IsInstalled = false,
                InstallGuidance = "Install Git"
            }
        };
        var service = new GitHubSetupService(git, new FakeGitHubService(), NullLogger<GitHubSetupService>.Instance);

        var result = await service.SetupAsync(
            Path.GetTempPath(),
            new GitSetupOptions { EnableGit = true });

        result.Succeeded.Should().BeFalse();
        result.FinalStage.Should().Be(GitHubSetupStage.CheckingGit);
        result.ErrorMessage.Should().Contain("Install Git");
    }

    [Fact]
    public async Task SetupAsync_LocalGitOnly_SucceedsWithoutGitHub()
    {
        var git = new FakeGitService
        {
            Environment = new GitEnvironmentInfo
            {
                IsInstalled = true,
                Version = "git version 2.45.1",
                UserName = "Dev",
                UserEmail = "dev@example.com",
                IsLfsInstalled = true
            }
        };

        var service = new GitHubSetupService(git, new FakeGitHubService(), NullLogger<GitHubSetupService>.Instance);
        var path = Path.Combine(Path.GetTempPath(), $"upl-setup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);

        try
        {
            var result = await service.SetupAsync(
                path,
                new GitSetupOptions { EnableGit = true, EnableGitHub = false, DefaultBranch = "main" });

            result.Succeeded.Should().BeTrue();
            result.LocalGitSucceeded.Should().BeTrue();
            result.GitHubSucceeded.Should().BeFalse();
            result.SyncStatus.Should().Be("LocalOnly");
            git.Initialized.Should().BeTrue();
            git.Committed.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public async Task SetupAsync_WhenGitHubAuthMissing_PreservesFailureStage()
    {
        var git = new FakeGitService
        {
            Environment = new GitEnvironmentInfo
            {
                IsInstalled = true,
                Version = "git version 2.45.1",
                UserName = "Dev",
                UserEmail = "dev@example.com"
            }
        };
        var github = new FakeGitHubService
        {
            Environment = new GitHubEnvironmentInfo
            {
                IsCliInstalled = true,
                IsAuthenticated = false,
                AuthGuidance = "Sign in required"
            }
        };

        var service = new GitHubSetupService(git, github, NullLogger<GitHubSetupService>.Instance);
        var result = await service.SetupAsync(
            Path.GetTempPath(),
            new GitSetupOptions
            {
                EnableGit = true,
                EnableGitHub = true,
                RepositoryName = "demo"
            });

        result.Succeeded.Should().BeFalse();
        result.FinalStage.Should().Be(GitHubSetupStage.VerifyingAuthentication);
    }

    [Fact]
    public async Task SetupAsync_SupportsCancellation()
    {
        var git = new FakeGitService
        {
            Environment = new GitEnvironmentInfo { IsInstalled = true, Version = "git" },
            ThrowOnInit = new OperationCanceledException()
        };
        var service = new GitHubSetupService(git, new FakeGitHubService(), NullLogger<GitHubSetupService>.Instance);

        var result = await service.SetupAsync(
            Path.GetTempPath(),
            new GitSetupOptions { EnableGit = true });

        result.FinalStage.Should().Be(GitHubSetupStage.Cancelled);
        result.Succeeded.Should().BeFalse();
    }

    [Fact]
    public async Task SetupAsync_WhenRepositoryNameConflicts_PreservesLocalGit()
    {
        var git = new FakeGitService
        {
            Environment = new GitEnvironmentInfo
            {
                IsInstalled = true,
                Version = "git",
                UserName = "Dev",
                UserEmail = "dev@example.com"
            }
        };
        var github = new FakeGitHubService
        {
            Environment = new GitHubEnvironmentInfo
            {
                IsCliInstalled = true,
                IsAuthenticated = true,
                AuthenticatedUser = "octocat"
            },
            RepositoryAvailable = false
        };
        var service = new GitHubSetupService(git, github, NullLogger<GitHubSetupService>.Instance);
        var path = Path.Combine(Path.GetTempPath(), $"upl-conflict-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);

        try
        {
            var result = await service.SetupAsync(
                path,
                new GitSetupOptions
                {
                    EnableGit = true,
                    EnableGitHub = true,
                    RepositoryName = "demo",
                    ConfirmOverwriteRemote = false
                });

            result.Succeeded.Should().BeFalse();
            result.LocalGitSucceeded.Should().BeTrue();
            result.GitHubSucceeded.Should().BeFalse();
            result.FinalStage.Should().Be(GitHubSetupStage.CreatingGitHubRepository);
            result.ErrorMessage.Should().Contain("already exists");
            git.Committed.Should().BeTrue();
            github.CreateCalled.Should().BeFalse();
        }
        finally
        {
            Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public async Task SetupAsync_WhenPushFails_PreservesLocalGitAndRepoUrl()
    {
        var git = new FakeGitService
        {
            Environment = new GitEnvironmentInfo
            {
                IsInstalled = true,
                Version = "git",
                UserName = "Dev",
                UserEmail = "dev@example.com"
            }
        };
        var github = new FakeGitHubService
        {
            Environment = new GitHubEnvironmentInfo
            {
                IsCliInstalled = true,
                IsAuthenticated = true,
                AuthenticatedUser = "octocat"
            },
            ThrowOnPush = new InvalidOperationException("git push failed (exit 1): rejected")
        };
        var service = new GitHubSetupService(git, github, NullLogger<GitHubSetupService>.Instance);
        var path = Path.Combine(Path.GetTempPath(), $"upl-push-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);

        try
        {
            var result = await service.SetupAsync(
                path,
                new GitSetupOptions
                {
                    EnableGit = true,
                    EnableGitHub = true,
                    RepositoryName = "demo"
                });

            result.Succeeded.Should().BeFalse();
            result.LocalGitSucceeded.Should().BeTrue();
            result.RepositoryUrl.Should().Be("https://github.com/test/demo");
            result.FinalStage.Should().Be(GitHubSetupStage.PushingProject);
            result.SyncStatus.Should().Be("GitHubFailed");
        }
        finally
        {
            Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public async Task SetupAsync_RetryAfterRemoteExists_ReusesRepository()
    {
        var git = new FakeGitService
        {
            Environment = new GitEnvironmentInfo
            {
                IsInstalled = true,
                Version = "git",
                UserName = "Dev",
                UserEmail = "dev@example.com"
            },
            OriginUrl = "https://github.com/octocat/demo"
        };
        var github = new FakeGitHubService
        {
            Environment = new GitHubEnvironmentInfo
            {
                IsCliInstalled = true,
                IsAuthenticated = true,
                AuthenticatedUser = "octocat"
            },
            RepositoryAvailable = false,
            ExistingRepositoryUrl = "https://github.com/octocat/demo"
        };
        var service = new GitHubSetupService(git, github, NullLogger<GitHubSetupService>.Instance);
        var path = Path.Combine(Path.GetTempPath(), $"upl-retry-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);

        try
        {
            var result = await service.SetupAsync(
                path,
                new GitSetupOptions
                {
                    EnableGit = true,
                    EnableGitHub = true,
                    RepositoryName = "demo",
                    ConfirmOverwriteRemote = true
                });

            result.Succeeded.Should().BeTrue();
            result.GitHubSucceeded.Should().BeTrue();
            github.CreateCalled.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private sealed class FakeGitService : IGitService
    {
        public GitEnvironmentInfo Environment { get; set; } = new();
        public bool Initialized { get; private set; }
        public bool Committed { get; private set; }
        public Exception? ThrowOnInit { get; set; }
        public string? OriginUrl { get; set; }

        public Task<GitEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Environment);

        public Task<bool> ValidateExecutableAsync(string? path, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<GitRepositoryStatus> GetRepositoryStatusAsync(
            string projectPath,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new GitRepositoryStatus
            {
                IsRepository = Initialized,
                CurrentBranch = "main",
                OriginUrl = OriginUrl,
                Remotes = string.IsNullOrWhiteSpace(OriginUrl) ? [] : ["origin"]
            });

        public Task InitializeRepositoryAsync(
            string projectPath,
            string defaultBranch,
            CancellationToken cancellationToken = default)
        {
            if (ThrowOnInit is not null)
            {
                throw ThrowOnInit;
            }

            Initialized = true;
            return Task.CompletedTask;
        }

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
            CancellationToken cancellationToken = default)
        {
            Committed = true;
            return Task.CompletedTask;
        }

        public Task AddRemoteAsync(
            string projectPath,
            string name,
            string url,
            bool overwriteExisting,
            CancellationToken cancellationToken = default)
        {
            OriginUrl = url;
            return Task.CompletedTask;
        }

        public Task PushAsync(
            string projectPath,
            string remoteName,
            string branch,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeGitHubService : IGitHubService
    {
        public GitHubEnvironmentInfo Environment { get; set; } = new()
        {
            IsCliInstalled = false
        };

        public bool RepositoryAvailable { get; set; } = true;
        public string? ExistingRepositoryUrl { get; set; }
        public bool CreateCalled { get; private set; }
        public Exception? ThrowOnPush { get; set; }

        public Task<GitHubEnvironmentInfo> DetectEnvironmentAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Environment);

        public Task<string?> GetAuthenticatedUserAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Environment.AuthenticatedUser);

        public Task<GitHubLoginResult> LoginAsync(
            IProgress<string>? outputProgress = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(GitHubLoginResult.Failed("not authenticated"));

        public Task<bool> CheckRepositoryAvailabilityAsync(
            string owner,
            string repositoryName,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(RepositoryAvailable);

        public Task<string> CreateRepositoryAsync(
            GitSetupOptions options,
            CancellationToken cancellationToken = default)
        {
            CreateCalled = true;
            if (!RepositoryAvailable)
            {
                return Task.FromResult(
                    ExistingRepositoryUrl ?? $"https://github.com/{Environment.AuthenticatedUser}/{options.RepositoryName}");
            }

            return Task.FromResult($"https://github.com/test/{options.RepositoryName}");
        }

        public Task PushRepositoryAsync(
            string projectPath,
            string remoteName,
            string branch,
            CancellationToken cancellationToken = default)
        {
            if (ThrowOnPush is not null)
            {
                throw ThrowOnPush;
            }

            return Task.CompletedTask;
        }
    }
}
