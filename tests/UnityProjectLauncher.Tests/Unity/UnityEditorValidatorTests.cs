using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Infrastructure.Unity;
using UnityProjectLauncher.Tests.Fakes;

namespace UnityProjectLauncher.Tests.Unity;

public sealed class UnityEditorValidatorTests
{
    [Fact]
    public async Task ValidateAsync_AcceptsValidUnityExecutable()
    {
        var fs = new InMemoryFileSystem();
        var editor = @"C:\Program Files\Unity\Hub\Editor\2022.3.10f1\Editor\Unity.exe";
        fs.AddFile(editor);

        var validator = new UnityEditorValidator(fs, NullLogger<UnityEditorValidator>.Instance);
        var result = await validator.ValidateAsync(editor);

        result.IsValid.Should().BeTrue();
        result.Version.Should().Be("2022.3.10f1");
        result.InstallationPath.Should().Be(@"C:\Program Files\Unity\Hub\Editor\2022.3.10f1");
    }

    [Fact]
    public async Task ValidateAsync_RejectsMissingPath()
    {
        var validator = new UnityEditorValidator(new InMemoryFileSystem(), NullLogger<UnityEditorValidator>.Instance);

        var result = await validator.ValidateAsync(@"C:\Missing\Unity.exe");

        result.IsValid.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ValidateAsync_RejectsNonUnityExecutable()
    {
        var fs = new InMemoryFileSystem();
        fs.AddFile(@"C:\Tools\NotUnity.exe");

        var validator = new UnityEditorValidator(fs, NullLogger<UnityEditorValidator>.Instance);
        var result = await validator.ValidateAsync(@"C:\Tools\NotUnity.exe");

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void TryCreateInstallation_MarksIncompleteWhenExecutableMissing()
    {
        var fs = new InMemoryFileSystem();
        var installDir = @"C:\Program Files\Unity\Hub\Editor\2021.3.5f1";
        fs.AddDirectory(Path.Combine(installDir, "Editor"));

        var validator = new UnityEditorValidator(fs, NullLogger<UnityEditorValidator>.Instance);
        var installation = validator.TryCreateInstallation(installDir, UnityDetectionSource.UnityHub);

        installation.Should().NotBeNull();
        installation!.Availability.Should().Be(UnityAvailabilityStatus.Incomplete);
        installation.Version.Should().Be("2021.3.5f1");
    }
}
