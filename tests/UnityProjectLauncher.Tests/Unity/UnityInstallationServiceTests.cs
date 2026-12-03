using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Infrastructure.Services;
using UnityProjectLauncher.Infrastructure.Unity;
using UnityProjectLauncher.Tests.Fakes;

namespace UnityProjectLauncher.Tests.Unity;

public sealed class UnityInstallationServiceTests
{
    [Fact]
    public async Task DetectInstalledEditorsAsync_DeduplicatesSameEditorPath()
    {
        var fs = new InMemoryFileSystem();
        var installDir = @"C:\Program Files\Unity\Hub\Editor\2022.3.10f1";
        var editor = Path.Combine(installDir, "Editor", "Unity.exe");
        fs.AddFile(editor);

        var hubDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "UnityHub");
        fs.AddDirectory(hubDir);
        fs.AddFile(
            Path.Combine(hubDir, "editors-v2.json"),
            """
            {
              "data": [
                {
                  "version": "2022.3.10f1",
                  "location": ["C:\\Program Files\\Unity\\Hub\\Editor\\2022.3.10f1"]
                }
              ]
            }
            """);

        // Also present via common path enumeration.
        fs.AddDirectory(@"C:\Program Files\Unity\Hub\Editor");
        fs.AddDirectory(installDir);

        var settings = new FakeSettingsService();
        var service = CreateService(fs, settings);

        var result = await service.DetectInstalledEditorsAsync();

        result.Should().ContainSingle(i => i.Version == "2022.3.10f1");
    }

    [Fact]
    public async Task AddManualInstallationAsync_PersistsPathAndRejectsDuplicates()
    {
        var fs = new InMemoryFileSystem();
        var editor = @"D:\Unity\2021.3.15f1\Editor\Unity.exe";
        fs.AddFile(editor);

        var settings = new FakeSettingsService();
        var service = CreateService(fs, settings);

        var first = await service.AddManualInstallationAsync(editor);
        var second = await service.AddManualInstallationAsync(editor);

        first.EditorPath.Should().Be(editor);
        second.EditorPath.Should().Be(first.EditorPath);
        settings.Settings.ManualUnityEditorPaths.Should().ContainSingle();
    }

    [Fact]
    public async Task AddManualInstallationAsync_ThrowsForInvalidExecutable()
    {
        var fs = new InMemoryFileSystem();
        fs.AddFile(@"D:\Tools\fake.exe");
        var service = CreateService(fs, new FakeSettingsService());

        var act = async () => await service.AddManualInstallationAsync(@"D:\Tools\fake.exe");

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task GetEditorVersionsAsync_ReturnsDistinctVersions()
    {
        var fs = new InMemoryFileSystem();
        fs.AddFile(@"C:\Editors\2022.3.10f1\Editor\Unity.exe");
        fs.AddFile(@"C:\Editors\2021.3.15f1\Editor\Unity.exe");

        var settings = new FakeSettingsService
        {
            Settings =
            {
                ManualUnityEditorPaths =
                {
                    @"C:\Editors\2022.3.10f1\Editor\Unity.exe",
                    @"C:\Editors\2021.3.15f1\Editor\Unity.exe"
                }
            }
        };

        var service = CreateService(fs, settings);
        var versions = await service.GetEditorVersionsAsync();

        versions.Should().BeEquivalentTo(["2022.3.10f1", "2021.3.15f1"]);
    }

    [Fact]
    public void ParseEditorsMetadata_ReadsV2AndLegacyFormats()
    {
        var v2 = """
                 {
                   "data": [
                     { "version": "6000.0.1f1", "location": ["C:\\Unity\\6000.0.1f1"] }
                   ]
                 }
                 """;

        var legacy = """
                     {
                       "2022.3.10f1": {
                         "version": "2022.3.10f1",
                         "location": ["C:\\Unity\\2022.3.10f1"]
                       }
                     }
                     """;

        UnityHubDiscovery.ParseEditorsMetadata(v2)
            .Should().ContainSingle(c => c.Version == "6000.0.1f1");

        UnityHubDiscovery.ParseEditorsMetadata(legacy)
            .Should().ContainSingle(c => c.Version == "2022.3.10f1");
    }

    [Fact]
    public void InstallationModel_ExposesNormalizedEditorPath()
    {
        var installation = new UnityInstallation
        {
            Version = "2022.3.10f1",
            EditorPath = @"C:\Unity\2022.3.10f1\Editor\Unity.exe",
            InstallationPath = @"C:\Unity\2022.3.10f1",
            Architecture = UnityArchitecture.X64,
            Availability = UnityAvailabilityStatus.Available,
            DetectionSource = UnityDetectionSource.Manual
        };

        installation.NormalizedEditorPath.Should().Be(
            Path.GetFullPath(@"C:\Unity\2022.3.10f1\Editor\Unity.exe"));
    }

    private static UnityInstallationService CreateService(InMemoryFileSystem fs, ISettingsService settings)
    {
        return new UnityInstallationService(
            new UnityHubDiscovery(fs, NullLogger<UnityHubDiscovery>.Instance),
            new UnityCommonPathDiscovery(fs),
            new UnityEditorValidator(fs, NullLogger<UnityEditorValidator>.Instance),
            settings,
            NullLogger<UnityInstallationService>.Instance);
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public AppSettings Settings { get; set; } = new();

        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
