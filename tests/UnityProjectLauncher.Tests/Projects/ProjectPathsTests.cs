using FluentAssertions;
using UnityProjectLauncher.Core.Projects;

namespace UnityProjectLauncher.Tests.Projects;

public sealed class ProjectPathsTests
{
    [Fact]
    public void GetDefaultGitHubProjectsFolder_UsesDocumentsGitHub()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "GitHub");

        var path = ProjectPaths.GetDefaultGitHubProjectsFolder(ensureExists: true);

        path.Should().Be(expected);
        Directory.Exists(path).Should().BeTrue();
    }

    [Fact]
    public void ResolveGitHubProjectsFolder_FallsBackToDefault_WhenPreferredMissing()
    {
        var path = ProjectPaths.ResolveGitHubProjectsFolder(null);
        path.Should().Be(ProjectPaths.GetDefaultGitHubProjectsFolder(ensureExists: false));
    }
}
