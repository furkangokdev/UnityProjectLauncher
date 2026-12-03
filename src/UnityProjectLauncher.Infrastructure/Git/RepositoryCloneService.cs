using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Git;

public sealed class RepositoryCloneService : IRepositoryCloneService
{
    private readonly IProcessRunner _processRunner;
    private readonly ILogger<RepositoryCloneService> _logger;

    public RepositoryCloneService(IProcessRunner processRunner, ILogger<RepositoryCloneService> logger)
    {
        _processRunner = processRunner;
        _logger = logger;
    }

    public async Task CloneAsync(
        string repositoryUrl,
        string destinationPath,
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(repositoryUrl))
        {
            throw new InvalidOperationException("Repository URL is required for clone.");
        }

        if (string.IsNullOrWhiteSpace(destinationPath))
        {
            throw new InvalidOperationException("Destination path is required for clone.");
        }

        var fullDestination = Path.GetFullPath(destinationPath);
        if (Directory.Exists(fullDestination))
        {
            if (Directory.EnumerateFileSystemEntries(fullDestination).Any())
            {
                throw new InvalidOperationException(
                    $"Destination folder already exists and is not empty: {fullDestination}");
            }
        }
        else
        {
            var parent = Path.GetDirectoryName(fullDestination);
            if (!string.IsNullOrWhiteSpace(parent))
            {
                Directory.CreateDirectory(parent);
            }
        }

        var git = ExecutableLocator.FindOnPath("git")
                  ?? throw new InvalidOperationException(
                      "Git was not found. Install Git for Windows from https://git-scm.com/download/win.");

        var redactingProgress = outputProgress is null
            ? null
            : new Progress<string>(line => outputProgress.Report(ProcessLogRedactor.Redact(line)));

        var result = await _processRunner.RunAsync(
            new ProcessStartRequest
            {
                FileName = git,
                Arguments = ["clone", repositoryUrl.Trim(), fullDestination],
                Timeout = TimeSpan.FromMinutes(15)
            },
            redactingProgress,
            cancellationToken).ConfigureAwait(false);

        if (result.WasCancelled)
        {
            throw new OperationCanceledException("git clone was cancelled.");
        }

        if (result.TimedOut)
        {
            throw new TimeoutException("git clone timed out.");
        }

        if (!result.Succeeded)
        {
            var detail = string.IsNullOrWhiteSpace(result.StandardError)
                ? result.StandardOutput
                : result.StandardError;
            _logger.LogWarning("git clone failed for {Url}", ProcessLogRedactor.Redact(repositoryUrl));
            throw new InvalidOperationException(
                $"git clone failed (exit {result.ExitCode}): {ProcessLogRedactor.Redact(detail).Trim()}");
        }
    }
}
