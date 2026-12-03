using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Infrastructure.Projects;
using UnityProjectLauncher.Infrastructure.Services;
using UnityProjectLauncher.Tests.Fakes;

namespace UnityProjectLauncher.Tests.Projects;

public sealed class UnityProjectServiceTests
{
    [Fact]
    public async Task ValidateProjectConfigurationAsync_FlagsMissingFields()
    {
        var service = CreateService(new InMemoryFileSystem(), new FakeHistory());
        var result = await service.ValidateProjectConfigurationAsync(new NewProjectConfiguration());

        result.IsValid.Should().BeFalse();
        result.Issues.Should().NotBeEmpty();
    }

    [Fact]
    public async Task CreateProjectAsync_FailsWhenUnityExecutableMissing()
    {
        var fs = new InMemoryFileSystem();
        var service = CreateService(fs, new FakeHistory());
        var location = Path.Combine(Path.GetTempPath(), $"upl-create-{Guid.NewGuid():N}");

        var configuration = new NewProjectConfiguration
        {
            ProjectName = "DemoGame",
            ProjectNamespace = "DemoGame",
            ProjectLocation = location,
            UnityEditorPath = @"C:\Missing\Unity.exe",
            UnityVersion = "2022.3.10f1",
            Template = new UnityProjectTemplate
            {
                Id = "fallback.3d",
                DisplayName = "3D",
                UsesDefaultEmptyProject = true
            },
            Folders = []
        };

        var result = await service.CreateProjectAsync(configuration);

        result.Succeeded.Should().BeFalse();
        result.FinalStage.Should().Be(ProjectCreationStage.ValidatingConfiguration);
    }

    [Fact]
    public async Task ProcessRunner_ReportsCancellation()
    {
        var runner = new Infrastructure.Process.ProcessRunner(
            NullLogger<Infrastructure.Process.ProcessRunner>.Instance);

        using var cts = new CancellationTokenSource();
        var runTask = runner.RunAsync(
            new ProcessStartRequest
            {
                FileName = "powershell",
                Arguments = ["-Command", "Start-Sleep -Seconds 30"],
                Timeout = TimeSpan.FromMinutes(1)
            },
            cancellationToken: cts.Token);

        await Task.Delay(200);
        cts.Cancel();

        var result = await runTask;
        result.WasCancelled.Should().BeTrue();
        result.Succeeded.Should().BeFalse();
    }

    private static UnityProjectService CreateService(IFileSystem fs, IProjectHistoryService history) =>
        new(
            new UnityTemplateDiscovery(fs, NullLogger<UnityTemplateDiscovery>.Instance),
            new FakeProcessRunner(),
            new FolderStructureGenerator(NullLogger<FolderStructureGenerator>.Instance),
            history,
            fs,
            NullLogger<UnityProjectService>.Instance);

    private sealed class FakeHistory : IProjectHistoryService
    {
        private readonly List<ProjectHistoryEntry> _entries = [];

        public IReadOnlyList<ProjectHistoryEntry> Entries => _entries;

        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task AddAsync(ProjectHistoryEntry entry, CancellationToken cancellationToken = default)
        {
            _entries.Add(entry);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(ProjectHistoryEntry entry, CancellationToken cancellationToken = default)
        {
            var index = _entries.FindIndex(e =>
                string.Equals(e.ProjectPath, entry.ProjectPath, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                _entries[index] = entry;
            }
            else
            {
                _entries.Add(entry);
            }

            return Task.CompletedTask;
        }

        public Task SaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeProcessRunner : IProcessRunner
    {
        public Task<ProcessExecutionResult> RunAsync(
            ProcessStartRequest request,
            IProgress<string>? outputProgress = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ProcessExecutionResult
            {
                ExitCode = 1,
                StandardOutput = string.Empty,
                StandardError = "fake failure",
                TimedOut = false,
                WasCancelled = false
            });
    }
}
