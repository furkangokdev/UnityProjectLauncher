using FluentAssertions;
using UnityProjectLauncher.Core.Git;

namespace UnityProjectLauncher.Tests.Git;

public sealed class GitHubAuthOutputParserTests
{
    [Theory]
    [InlineData("! First copy your one-time code: ABCD-1234", "ABCD-1234")]
    [InlineData("One-time code (ABCD-1234) copied to clipboard", "ABCD-1234")]
    public void TryParseDeviceCode_ExtractsCode(string line, string expected)
    {
        GitHubAuthOutputParser.TryParseDeviceCode(line, out var code).Should().BeTrue();
        code.Should().Be(expected);
    }

    [Theory]
    [InlineData("Open this URL to continue in your web browser: https://github.com/login/device")]
    [InlineData("Press Enter to open https://github.com/login/device in your browser...")]
    public void TryParseVerificationUrl_ExtractsUrl(string line)
    {
        GitHubAuthOutputParser.TryParseVerificationUrl(line, out var url).Should().BeTrue();
        url.Should().Be("https://github.com/login/device");
    }

    [Fact]
    public void IsPressEnterPrompt_DetectsPrompt()
    {
        GitHubAuthOutputParser.IsPressEnterPrompt("Press Enter to open https://github.com/login/device in your browser...")
            .Should().BeTrue();
    }
}
