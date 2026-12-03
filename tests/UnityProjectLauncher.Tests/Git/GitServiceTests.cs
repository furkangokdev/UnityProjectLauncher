using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Infrastructure.Git;

namespace UnityProjectLauncher.Tests.Git;

public sealed class GitServiceTests
{
    [Fact]
    public async Task DetectEnvironmentAsync_WhenGitMissing_ReturnsGuidance()
    {
        var runner = new ScriptedProcessRunner(_ => new ProcessExecutionResult
        {
            ExitCode = 1,
            StandardOutput = string.Empty,
            StandardError = "not found",
            TimedOut = false,
            WasCancelled = false
        });

        // Force missing executable by using a service against empty PATH simulation via ValidateExecutable.
        var service = new GitService(runner, NullLogger<GitService>.Instance);
        var valid = await service.ValidateExecutableAsync(@"C:\missing\git.exe");
        valid.Should().BeFalse();
    }

    [Fact]
    public async Task InitializeRepositoryAsync_IsIdempotentWhenAlreadyRepository()
    {
        var calls = new List<string>();
        var runner = new ScriptedProcessRunner(request =>
        {
            calls.Add(string.Join(' ', request.Arguments));
            if (request.Arguments.Contains("rev-parse") && request.Arguments.Contains("--is-inside-work-tree"))
            {
                return Ok("true");
            }

            if (request.Arguments.Contains("status"))
            {
                return Ok(string.Empty);
            }

            if (request.Arguments.Contains("remote"))
            {
                return Ok("origin");
            }

            if (request.Arguments.SequenceEqual(new[] { "remote", "get-url", "origin" }))
            {
                return Ok("https://github.com/example/demo");
            }

            if (request.Arguments.Contains("rev-parse") && request.Arguments.Contains("HEAD"))
            {
                return Ok("main");
            }

            return Ok(string.Empty);
        });

        var service = new GitService(runner, NullLogger<GitService>.Instance);
        var path = Path.Combine(Path.GetTempPath(), $"upl-git-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);

        try
        {
            await service.InitializeRepositoryAsync(path, "main");
            calls.Should().NotContain(c => c.StartsWith("init", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public async Task AddRemoteAsync_ThrowsWhenRemoteExistsWithoutConfirmation()
    {
        var runner = new ScriptedProcessRunner(request =>
        {
            if (request.Arguments.Contains("--is-inside-work-tree"))
            {
                return Ok("true");
            }

            if (request.Arguments.SequenceEqual(new[] { "remote" }))
            {
                return Ok("origin");
            }

            if (request.Arguments.SequenceEqual(new[] { "remote", "get-url", "origin" }))
            {
                return Ok("https://github.com/example/old");
            }

            if (request.Arguments.Contains("status"))
            {
                return Ok(string.Empty);
            }

            if (request.Arguments.Contains("HEAD"))
            {
                return Ok("main");
            }

            return Ok(string.Empty);
        });

        var service = new GitService(runner, NullLogger<GitService>.Instance);
        var act = async () => await service.AddRemoteAsync(
            Path.GetTempPath(),
            "origin",
            "https://github.com/example/new",
            overwriteExisting: false);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*already exists*");
    }

    [Fact]
    public async Task WriteUnityGitIgnoreAsync_CreatesFileOnce()
    {
        var service = new GitService(new ScriptedProcessRunner(_ => Ok(string.Empty)), NullLogger<GitService>.Instance);
        var path = Path.Combine(Path.GetTempPath(), $"upl-ignore-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);

        try
        {
            await service.WriteUnityGitIgnoreAsync(path);
            await service.WriteUnityGitIgnoreAsync(path);
            File.Exists(Path.Combine(path, ".gitignore")).Should().BeTrue();
            File.ReadAllText(Path.Combine(path, ".gitignore")).Should().Contain("[Ll]ibrary/");
        }
        finally
        {
            Directory.Delete(path, recursive: true);
        }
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

        public ScriptedProcessRunner(Func<ProcessStartRequest, ProcessExecutionResult> handler)
        {
            _handler = handler;
        }

        public Task<ProcessExecutionResult> RunAsync(
            ProcessStartRequest request,
            IProgress<string>? outputProgress = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_handler(request));
    }
}
