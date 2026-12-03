using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Projects;
using UnityProjectLauncher.Infrastructure.Projects;

namespace UnityProjectLauncher.Tests.Projects;

public sealed class UnityProjectDetectionTests
{
    [Fact]
    public void TryReadVersion_ParsesProjectVersionFile()
    {
        const string contents = """
            m_EditorVersion: 2022.3.10f1
            m_EditorVersionWithRevision: 2022.3.10f1 (b9e66616521c)
            """;

        UnityProjectVersionReader.TryReadVersion(contents).Should().Be("2022.3.10f1");
    }

    [Fact]
    public void DetectUnityProject_WhenMarkersPresent_ReturnsUnityProject()
    {
        var root = Path.Combine(Path.GetTempPath(), $"upl-detect-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "Assets"));
        Directory.CreateDirectory(Path.Combine(root, "Packages"));
        Directory.CreateDirectory(Path.Combine(root, "ProjectSettings"));
        File.WriteAllText(Path.Combine(root, "Packages", "manifest.json"), "{}");
        File.WriteAllText(
            Path.Combine(root, "ProjectSettings", "ProjectVersion.txt"),
            "m_EditorVersion: 6000.0.23f1\n");

        try
        {
            var service = new ProjectDetectionService(
                new PhysicalFileSystemAdapter(),
                new FakeUnityInstallations(),
                NullLogger<ProjectDetectionService>.Instance);

            var result = service.DetectUnityProject(root);
            result.IsUnityProject.Should().BeTrue();
            result.DetectedVersion.Should().Be("6000.0.23f1");
            result.HasAssetsFolder.Should().BeTrue();
            result.HasPackagesManifest.Should().BeTrue();
            result.HasProjectVersionFile.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void DetectUnityProject_WhenNotUnity_ReturnsWarning()
    {
        var root = Path.Combine(Path.GetTempPath(), $"upl-detect-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "README.md"), "hello");

        try
        {
            var service = new ProjectDetectionService(
                new PhysicalFileSystemAdapter(),
                new FakeUnityInstallations(),
                NullLogger<ProjectDetectionService>.Instance);

            var result = service.DetectUnityProject(root);
            result.IsUnityProject.Should().BeFalse();
            result.Warning.Should().Contain("does not look like a Unity project");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class PhysicalFileSystemAdapter : IFileSystem
    {
        public bool FileExists(string path) => File.Exists(path);

        public bool DirectoryExists(string path) => Directory.Exists(path);

        public IEnumerable<string> EnumerateDirectories(string path) =>
            Directory.Exists(path) ? Directory.EnumerateDirectories(path) : [];

        public Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken = default) =>
            File.ReadAllTextAsync(path, cancellationToken);

        public Stream OpenRead(string path) => File.OpenRead(path);
    }

    private sealed class FakeUnityInstallations : IUnityInstallationService
    {
        public Task<IReadOnlyList<UnityInstallation>> DetectInstalledEditorsAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<UnityInstallation>>([]);

        public Task<UnityEditorValidationResult> ValidateEditorAsync(
            string path,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new UnityEditorValidationResult { IsValid = false });

        public Task<IReadOnlyList<string>> GetEditorVersionsAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);

        public Task<UnityInstallation> AddManualInstallationAsync(
            string path,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
