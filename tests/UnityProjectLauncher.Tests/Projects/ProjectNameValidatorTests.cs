using FluentAssertions;
using UnityProjectLauncher.Core.Projects;

namespace UnityProjectLauncher.Tests.Projects;

public sealed class ProjectNameValidatorTests
{
    [Theory]
    [InlineData("MyGame")]
    [InlineData("My_Game")]
    [InlineData("Game 01")]
    public void IsValid_AcceptsValidNames(string name)
    {
        ProjectNameValidator.IsValid(name, out var error).Should().BeTrue();
        error.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1Game")]
    [InlineData("Game?")]
    public void IsValid_RejectsInvalidNames(string name)
    {
        ProjectNameValidator.IsValid(name, out var error).Should().BeFalse();
        error.Should().NotBeNullOrWhiteSpace();
    }
}
