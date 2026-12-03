using FluentAssertions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Unity;

namespace UnityProjectLauncher.Tests.Unity;

public sealed class UnityVersionParserTests
{
    [Theory]
    [InlineData("2022.3.10f1", "2022.3.10f1")]
    [InlineData("6000.0.23f1", "6000.0.23f1")]
    [InlineData("2021.3.15f1-x86_64", "2021.3.15f1")]
    [InlineData("2019.4.40f1-arm64", "2019.4.40f1")]
    public void TryParse_AcceptsValidUnityVersions(string input, string expected)
    {
        var success = UnityVersionParser.TryParse(input, out var version);

        success.Should().BeTrue();
        version.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-version")]
    [InlineData("Unity")]
    public void TryParse_RejectsInvalidValues(string? input)
    {
        UnityVersionParser.TryParse(input, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(@"C:\Program Files\Unity\Hub\Editor\2022.3.10f1\Editor\Unity.exe", "2022.3.10f1")]
    [InlineData(@"D:\UnityEditors\6000.0.5f1", "6000.0.5f1")]
    public void TryExtractVersionFromPath_FindsVersionFolder(string path, string expected)
    {
        UnityVersionParser.TryExtractVersionFromPath(path).Should().Be(expected);
    }

    [Theory]
    [InlineData("2022.3.10f1-x86_64", UnityArchitecture.X64)]
    [InlineData("2022.3.10f1-arm64", UnityArchitecture.Arm64)]
    [InlineData("2022.3.10f1-win32", UnityArchitecture.X86)]
    [InlineData("2022.3.10f1", UnityArchitecture.X64)]
    public void ParseArchitecture_DetectsKnownArchitectures(string input, UnityArchitecture expected)
    {
        UnityVersionParser.ParseArchitecture(input).Should().Be(expected);
    }
}
