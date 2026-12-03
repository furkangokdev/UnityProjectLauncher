using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Infrastructure.Services;

namespace UnityProjectLauncher.Tests.Projects;

public sealed class ProjectHistoryServiceTests
{
    [Fact]
    public async Task AddAsync_PersistsAndDeduplicatesByPath()
    {
        var path = Path.Combine(Path.GetTempPath(), $"upl-history-{Guid.NewGuid():N}.json");

        try
        {
            var service = new ProjectHistoryService(NullLogger<ProjectHistoryService>.Instance, path);
            await service.AddAsync(new ProjectHistoryEntry
            {
                ProjectName = "One",
                ProjectPath = @"C:\Games\One",
                UnityVersion = "2022.3.10f1",
                Template = "3D"
            });

            await service.AddAsync(new ProjectHistoryEntry
            {
                ProjectName = "One Updated",
                ProjectPath = @"C:\Games\One",
                UnityVersion = "2022.3.10f1",
                Template = "URP"
            });

            var reloaded = new ProjectHistoryService(NullLogger<ProjectHistoryService>.Instance, path);
            await reloaded.LoadAsync();

            reloaded.Entries.Should().ContainSingle();
            reloaded.Entries[0].ProjectName.Should().Be("One Updated");
            reloaded.Entries[0].Template.Should().Be("URP");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
