using FluentAssertions;
using UnityProjectLauncher.Core.Unity;

namespace UnityProjectLauncher.Tests.Unity;

public sealed class UnityPathRulesTests
{
    [Fact]
    public void IsUnityExecutableFileName_AcceptsUnityExe()
    {
        UnityPathRules.IsUnityExecutableFileName(@"C:\Editors\Unity.exe").Should().BeTrue();
        UnityPathRules.IsUnityExecutableFileName(@"C:\Editors\unity.exe").Should().BeTrue();
    }

    [Fact]
    public void IsUnityExecutableFileName_RejectsOtherFiles()
    {
        UnityPathRules.IsUnityExecutableFileName(@"C:\Editors\UnityHub.exe").Should().BeFalse();
        UnityPathRules.IsUnityExecutableFileName(@"C:\Editors\Editor.dll").Should().BeFalse();
        UnityPathRules.IsUnityExecutableFileName(null).Should().BeFalse();
    }

    [Fact]
    public void ResolveInstallationPath_UsesParentOfEditorFolder()
    {
        var install = UnityPathRules.ResolveInstallationPath(
            @"C:\Program Files\Unity\Hub\Editor\2022.3.10f1\Editor\Unity.exe");

        install.Should().Be(@"C:\Program Files\Unity\Hub\Editor\2022.3.10f1");
    }

    [Fact]
    public void PathsEqual_IgnoresTrailingSeparatorsAndCase()
    {
        UnityPathRules.PathsEqual(
                @"C:\Unity\Editor\Unity.exe",
                @"c:\unity\editor\Unity.exe\")
            .Should().BeTrue();
    }

    [Fact]
    public void GetCandidateExecutablePaths_ForDirectory_IncludesNestedEditor()
    {
        var candidates = UnityPathRules
            .GetCandidateExecutablePaths(@"C:\Program Files\Unity\Hub\Editor\2022.3.10f1")
            .ToArray();

        candidates.Should().Contain(@"C:\Program Files\Unity\Hub\Editor\2022.3.10f1\Editor\Unity.exe");
        candidates.Should().Contain(@"C:\Program Files\Unity\Hub\Editor\2022.3.10f1\Unity.exe");
    }
}
