using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Infrastructure.Services;

namespace UnityProjectLauncher.Tests.Services;

public sealed class ThemeServiceTests
{
    [Fact]
    public async Task SetThemeAsync_UpdatesCurrentThemeAndRaisesEvent()
    {
        var path = Path.Combine(Path.GetTempPath(), $"upl-theme-{Guid.NewGuid():N}.json");

        try
        {
            var settings = new JsonSettingsService(NullLogger<JsonSettingsService>.Instance, path);
            var themeService = new ThemeService(settings, NullLogger<ThemeService>.Instance);

            AppTheme? raised = null;
            themeService.ThemeChanged += (_, theme) => raised = theme;

            await themeService.SetThemeAsync(AppTheme.Dark);

            themeService.CurrentTheme.Should().Be(AppTheme.Dark);
            settings.Settings.Theme.Should().Be(AppTheme.Dark);
            raised.Should().Be(AppTheme.Dark);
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
