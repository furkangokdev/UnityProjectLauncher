using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public sealed class ProcessStartRequest
{
    public required string FileName { get; init; }

    public required IReadOnlyList<string> Arguments { get; init; }

    public string? WorkingDirectory { get; init; }

    public TimeSpan? Timeout { get; init; }

    /// <summary>
    /// When true, standard input is redirected so the caller can supply input without a console.
    /// </summary>
    public bool RedirectStandardInput { get; init; }

    /// <summary>
    /// Optional text written to standard input after the process starts (for example a newline
    /// to satisfy interactive "Press Enter" prompts).
    /// </summary>
    public string? StandardInputText { get; init; }

    /// <summary>
    /// When true (default), standard input is closed after <see cref="StandardInputText"/> is written.
    /// Set false for long-running interactive flows that must keep stdin open.
    /// </summary>
    public bool CloseStandardInputAfterWrite { get; init; } = true;
}

public interface IProcessRunner
{
    Task<ProcessExecutionResult> RunAsync(
        ProcessStartRequest request,
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default);
}
