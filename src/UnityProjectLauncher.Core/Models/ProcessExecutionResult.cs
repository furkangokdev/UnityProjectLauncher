namespace UnityProjectLauncher.Core.Models;

public sealed class ProcessExecutionResult
{
    public required int ExitCode { get; init; }

    public required string StandardOutput { get; init; }

    public required string StandardError { get; init; }

    public bool TimedOut { get; init; }

    public bool WasCancelled { get; init; }

    public bool Succeeded => !TimedOut && !WasCancelled && ExitCode == 0;
}
