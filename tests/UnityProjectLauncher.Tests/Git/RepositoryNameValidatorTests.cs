using FluentAssertions;
using UnityProjectLauncher.Core.Git;

namespace UnityProjectLauncher.Tests.Git;

public sealed class RepositoryNameValidatorTests
{
    [Theory]
    [InlineData("My Game", "My-Game")]
    [InlineData("Demo_01", "Demo_01")]
    public void SuggestFromProjectName_SanitizesInvalidCharacters(string input, string expected)
    {
        RepositoryNameValidator.SuggestFromProjectName(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("valid-repo")]
    [InlineData("Repo_1.0")]
    public void IsValid_AcceptsGitHubFriendlyNames(string name)
    {
        RepositoryNameValidator.IsValid(name, out _).Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("bad repo")]
    [InlineData("no/slash")]
    public void IsValid_RejectsInvalidNames(string name)
    {
        RepositoryNameValidator.IsValid(name, out var error).Should().BeFalse();
        error.Should().NotBeNullOrWhiteSpace();
    }
}
