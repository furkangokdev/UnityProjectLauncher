using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Infrastructure.Process;

namespace UnityProjectLauncher.Tests.Process;

public sealed class ProcessRunnerTests
{
    [Fact]
    public async Task RunAsync_WhenExecutableMissing_ReturnsFailedResultInsteadOfThrowing()
    {
        var runner = new ProcessRunner(NullLogger<ProcessRunner>.Instance);

        var result = await runner.RunAsync(new ProcessStartRequest
        {
            FileName = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing-tool.exe"),
            Arguments = ["--help"]
        });

        result.Succeeded.Should().BeFalse();
        result.ExitCode.Should().Be(-1);
        result.StandardError.Should().Contain("Failed to start");
    }

    [Fact]
    public async Task RunAsync_SupportsCancellation()
    {
        var runner = new ProcessRunner(NullLogger<ProcessRunner>.Instance);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        var result = await runner.RunAsync(
            new ProcessStartRequest
            {
                FileName = "powershell",
                Arguments = ["-NoProfile", "-Command", "Start-Sleep -Seconds 30"],
                Timeout = TimeSpan.FromMinutes(1)
            },
            cancellationToken: cts.Token);

        result.WasCancelled.Should().BeTrue();
        result.Succeeded.Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_CanRedirectStandardInput()
    {
        var runner = new ProcessRunner(NullLogger<ProcessRunner>.Instance);

        var result = await runner.RunAsync(new ProcessStartRequest
        {
            FileName = "powershell",
            Arguments = ["-NoProfile", "-Command", "$input | Write-Output"],
            RedirectStandardInput = true,
            StandardInputText = "hello-auth\n",
            Timeout = TimeSpan.FromSeconds(15)
        });

        result.Succeeded.Should().BeTrue();
        result.StandardOutput.Should().Contain("hello-auth");
    }
}
