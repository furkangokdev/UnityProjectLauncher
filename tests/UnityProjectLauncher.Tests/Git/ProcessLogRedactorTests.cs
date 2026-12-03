using FluentAssertions;
using UnityProjectLauncher.Core.Git;

namespace UnityProjectLauncher.Tests.Git;

public sealed class ProcessLogRedactorTests
{
    [Theory]
    [InlineData("token=abc123", "token=[REDACTED]")]
    [InlineData("Authorization: BearerSecret", "Authorization: [REDACTED]")]
    [InlineData("ghp_abcdefghijklmnopqrstuvwxyz", "ghp_[REDACTED]")]
    public void Redact_RemovesSensitiveValues(string input, string expected)
    {
        ProcessLogRedactor.Redact(input).Should().Be(expected);
    }

    [Fact]
    public void Redact_LeavesNormalLogsUntouched()
    {
        ProcessLogRedactor.Redact("Initialized empty Git repository").Should()
            .Be("Initialized empty Git repository");
    }
}
