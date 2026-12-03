using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Git;

internal sealed class GitHubCliExecutor
{
    private readonly IProcessRunner _processRunner;
    private readonly ILogger _logger;
    private string? _ghPath;

    public GitHubCliExecutor(IProcessRunner processRunner, ILogger logger)
    {
        _processRunner = processRunner;
        _logger = logger;
    }

    public string ResolveGhPath()
    {
        _ghPath ??= ExecutableLocator.FindOnPath("gh")
                    ?? throw new InvalidOperationException("GitHub CLI (gh) was not found.");
        return _ghPath;
    }

    public void SetGhPath(string path) => _ghPath = path;

    public async Task<ProcessExecutionResult> RunAsync(
        IReadOnlyList<string> args,
        string? workingDirectory = null,
        CancellationToken cancellationToken = default,
        IProgress<string>? outputProgress = null,
        TimeSpan? timeout = null)
    {
        var gh = ResolveGhPath();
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

    public void EnsureSuccess(ProcessExecutionResult result, string operation)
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
            _logger.LogWarning("{Operation} failed with exit {ExitCode}", operation, result.ExitCode);
            throw new InvalidOperationException(
                $"{operation} failed (exit {result.ExitCode}): {ProcessLogRedactor.Redact(detail).Trim()}");
        }
    }
}
