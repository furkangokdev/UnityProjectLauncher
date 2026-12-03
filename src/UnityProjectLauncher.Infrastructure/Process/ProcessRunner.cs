using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Process;

public sealed class ProcessRunner : IProcessRunner
{
    private readonly ILogger<ProcessRunner> _logger;

    public ProcessRunner(ILogger<ProcessRunner> logger)
    {
        _logger = logger;
    }

    public async Task<ProcessExecutionResult> RunAsync(
        ProcessStartRequest request,
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.FileName);

        var startInfo = new ProcessStartInfo
        {
            FileName = request.FileName,
            WorkingDirectory = request.WorkingDirectory
                               ?? Path.GetDirectoryName(request.FileName)
                               ?? Environment.CurrentDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = request.RedirectStandardInput,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        foreach (var argument in request.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        _logger.LogInformation(
            "Starting process {FileName} with {ArgCount} argument(s).",
            request.FileName,
            request.Arguments.Count);

        System.Diagnostics.Process? process = null;
        try
        {
            process = new System.Diagnostics.Process
            {
                StartInfo = startInfo,
                EnableRaisingEvents = true
            };

            var stdout = new StringBuilder();
            var stderr = new StringBuilder();
            var stdoutTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var stderrTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            process.OutputDataReceived += (_, args) =>
            {
                if (args.Data is null)
                {
                    stdoutTcs.TrySetResult();
                    return;
                }

                var redactedOut = ProcessLogRedactor.Redact(args.Data);
                lock (stdout)
                {
                    stdout.AppendLine(redactedOut);
                }

                TryReport(outputProgress, redactedOut);
            };

            process.ErrorDataReceived += (_, args) =>
            {
                if (args.Data is null)
                {
                    stderrTcs.TrySetResult();
                    return;
                }

                var redactedErr = ProcessLogRedactor.Redact(args.Data);
                lock (stderr)
                {
                    stderr.AppendLine(redactedErr);
                }

                TryReport(outputProgress, redactedErr);
            };

            try
            {
                if (!process.Start())
                {
                    return FailedStart($"Failed to start process '{request.FileName}'.");
                }
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
            {
                _logger.LogWarning(ex, "Process startup failed for {FileName}.", request.FileName);
                return FailedStart($"Failed to start '{request.FileName}': {ex.Message}");
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (request.RedirectStandardInput)
            {
                try
                {
                    if (!string.IsNullOrEmpty(request.StandardInputText))
                    {
                        await process.StandardInput.WriteAsync(request.StandardInputText)
                            .ConfigureAwait(false);
                        await process.StandardInput.FlushAsync().ConfigureAwait(false);
                    }

                    // Keep stdin open for interactive flows unless the caller asks to close it.
                    // Closing early sends EOF and can abort GitHub CLI prompts mid-auth.
                    if (request.CloseStandardInputAfterWrite)
                    {
                        process.StandardInput.Close();
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or IOException or ObjectDisposedException)
                {
                    _logger.LogDebug(ex, "Unable to write redirected standard input for {FileName}.", request.FileName);
                }
            }

            using var timeoutCts = request.Timeout is { } timeout
                ? new CancellationTokenSource(timeout)
                : null;
            using var linkedCts = timeoutCts is null
                ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
                : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            var cancelled = false;
            var timedOut = false;

            try
            {
                await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
                await Task.WhenAll(stdoutTcs.Task, stderrTcs.Task).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                cancelled = cancellationToken.IsCancellationRequested;
                timedOut = !cancelled;

                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
                        await Task.WhenAny(
                                Task.WhenAll(stdoutTcs.Task, stderrTcs.Task),
                                Task.Delay(TimeSpan.FromSeconds(2)))
                            .ConfigureAwait(false);
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or Win32Exception)
                {
                    _logger.LogWarning(ex, "Failed to terminate process {FileName}.", request.FileName);
                }
            }

            string stdoutText;
            string stderrText;
            lock (stdout)
            {
                stdoutText = stdout.ToString();
            }

            lock (stderr)
            {
                stderrText = stderr.ToString();
            }

            return new ProcessExecutionResult
            {
                ExitCode = process.HasExited ? process.ExitCode : -1,
                StandardOutput = stdoutText,
                StandardError = stderrText,
                TimedOut = timedOut,
                WasCancelled = cancelled
            };
        }
        finally
        {
            process?.Dispose();
        }
    }

    private static ProcessExecutionResult FailedStart(string message) =>
        new()
        {
            ExitCode = -1,
            StandardOutput = string.Empty,
            StandardError = message,
            TimedOut = false,
            WasCancelled = false
        };

    private static void TryReport(IProgress<string>? progress, string line)
    {
        if (progress is null)
        {
            return;
        }

        try
        {
            progress.Report(line);
        }
        catch (Exception)
        {
            // Progress handlers (UI bindings) must never tear down process execution.
        }
    }
}
