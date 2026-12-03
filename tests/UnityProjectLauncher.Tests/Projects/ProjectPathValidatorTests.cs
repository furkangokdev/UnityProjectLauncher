using FluentAssertions;
using UnityProjectLauncher.Core.Projects;

namespace UnityProjectLauncher.Tests.Projects;

public sealed class ProjectPathValidatorTests
{
    [Fact]
    public void IsValidLocation_RejectsEmpty()
    {
        ProjectPathValidator.IsValidLocation("", out var error).Should().BeFalse();
        error.Should().NotBeNull();
    }

    [Fact]
    public void CanCreateProjectAt_RejectsNonEmptyDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"upl-dir-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "file.txt"), "x");

        try
        {
            ProjectPathValidator.CanCreateProjectAt(path, out var error).Should().BeFalse();
            error.Should().Contain("not empty");
        }
        finally
        {
            Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public void CanCreateProjectAt_AllowsMissingDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"upl-missing-{Guid.NewGuid():N}");
        ProjectPathValidator.CanCreateProjectAt(path, out var error).Should().BeTrue();
        error.Should().BeNull();
    }
}
