using FluentAssertions;
using UnityProjectLauncher.Core.Projects;

namespace UnityProjectLauncher.Tests.Projects;

public sealed class NamespaceGeneratorTests
{
    [Fact]
    public void FromProjectName_UsesCompanyAndProject()
    {
        NamespaceGenerator.FromProjectName("my game", "acme labs")
            .Should().Be("Acme_Labs.My_Game");
    }

    [Fact]
    public void FromProjectName_FallsBackWithoutCompany()
    {
        NamespaceGenerator.FromProjectName("Demo").Should().Be("Demo");
    }

    [Fact]
    public void IsValid_RejectsInvalidSegments()
    {
        NamespaceGenerator.IsValid("1Bad.Namespace", out _).Should().BeFalse();
        NamespaceGenerator.IsValid("Good.Namespace", out _).Should().BeTrue();
    }
}
