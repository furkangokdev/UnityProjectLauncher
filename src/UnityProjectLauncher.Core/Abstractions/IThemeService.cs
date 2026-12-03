using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IThemeService
{
    AppTheme CurrentTheme { get; }

    event EventHandler<AppTheme>? ThemeChanged;

    void ApplyTheme(AppTheme theme);

    Task SetThemeAsync(AppTheme theme, CancellationToken cancellationToken = default);
}
