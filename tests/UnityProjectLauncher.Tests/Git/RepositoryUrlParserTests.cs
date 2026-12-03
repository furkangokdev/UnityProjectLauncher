using FluentAssertions;
using UnityProjectLauncher.Core.Git;

namespace UnityProjectLauncher.Tests.Git;

public sealed class RepositoryUrlParserTests
{
    [Theory]
    [InlineData("https://github.com/octocat/Hello-World", "octocat", "Hello-World")]
    [InlineData("https://github.com/octocat/Hello-World.git", "octocat", "Hello-World")]
    [InlineData("git@github.com:octocat/Hello-World.git", "octocat", "Hello-World")]
    [InlineData("octocat/Hello-World", "octocat", "Hello-World")]
    public void TryParse_AcceptsCommonGitHubForms(string input, string owner, string name)
    {
        RepositoryUrlParser.TryParse(input, out var reference, out var error).Should().BeTrue();
        error.Should().BeNull();
        reference!.Owner.Should().Be(owner);
        reference.Name.Should().Be(name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a repo")]
    [InlineData("https://gitlab.com/octocat/Hello-World")]
    public void TryParse_RejectsInvalidInput(string input)
    {
        RepositoryUrlParser.TryParse(input, out var reference, out var error).Should().BeFalse();
        reference.Should().BeNull();
        error.Should().NotBeNullOrWhiteSpace();
    }
}
