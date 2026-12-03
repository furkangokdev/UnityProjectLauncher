using FluentAssertions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Tests.Git;

public sealed class UnityGitIgnoreGeneratorTests
{
    [Fact]
    public void Generate_ExcludesUnityGeneratedFoldersAndKeepsProjectRoots()
    {
        var ignore = UnityGitIgnoreGenerator.Generate(GitIgnorePreset.UnityStandard);

        ignore.Should().Contain("[Ll]ibrary/");
        ignore.Should().Contain("[Tt]emp/");
        ignore.Should().Contain("[Oo]bj/");
        ignore.Should().Contain("[Bb]uild/");
        ignore.Should().Contain("[Bb]uilds/");
        ignore.Should().Contain("[Ll]ogs/");
        ignore.Should().Contain("[Uu]ser[Ss]ettings/");
        ignore.Should().Contain("[Mm]emoryCaptures/");
        ignore.Should().Contain("[Rr]ecordings/");
        ignore.Should().Contain(".vs/");

        // Preserve Unity project roots — ignore must not exclude entire folders.
        ignore.Should().NotContain("\nAssets/\n");
        ignore.Should().NotContain("\n[Aa]ssets/\n");
        ignore.Should().NotContain("ProjectSettings/");
        ignore.Should().NotContain("Packages/");
    }
}
