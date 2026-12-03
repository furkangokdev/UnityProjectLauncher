using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public sealed class ProcessStartRequest
{
    public required string FileName { get; init; }

    public required IReadOnlyList<string> Arguments { get; init; }

    public string? WorkingDirectory { get; init; }

    public TimeSpan? Timeout { get; init; }
}

public interface IProcessRunner
{
    Task<ProcessExecutionResult> RunAsync(
        ProcessStartRequest request,
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default);
}
