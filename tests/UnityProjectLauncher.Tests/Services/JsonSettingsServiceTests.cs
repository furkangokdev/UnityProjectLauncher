using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Infrastructure.Services;

namespace UnityProjectLauncher.Tests.Services;

public sealed class JsonSettingsServiceTests
{
    [Fact]
    public async Task SaveAsync_Then_LoadAsync_PersistsTheme()
    {
        var path = Path.Combine(Path.GetTempPath(), $"upl-settings-{Guid.NewGuid():N}.json");

        try
        {
            var service = new JsonSettingsService(NullLogger<JsonSettingsService>.Instance, path);
            service.Settings.Theme = AppTheme.Dark;

            await service.SaveAsync();

            var reloaded = new JsonSettingsService(NullLogger<JsonSettingsService>.Instance, path);
            await reloaded.LoadAsync();

            reloaded.Settings.Theme.Should().Be(AppTheme.Dark);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task LoadAsync_WhenFileMissing_UsesDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"upl-missing-{Guid.NewGuid():N}.json");
        var service = new JsonSettingsService(NullLogger<JsonSettingsService>.Instance, path);

        await service.LoadAsync();

        service.Settings.Theme.Should().Be(AppTheme.Light);
    }
}
