using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.App.Services;
using UnityProjectLauncher.App.ViewModels;
using UnityProjectLauncher.App.ViewModels.Wizard;
using UnityProjectLauncher.App.Views;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Infrastructure.DependencyInjection;

namespace UnityProjectLauncher.App;

public partial class App : Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _host = Host.CreateDefaultBuilder()
            .ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.AddDebug();
                logging.AddConsole();
                logging.SetMinimumLevel(LogLevel.Information);
            })
            .ConfigureServices(ConfigureServices)
            .Build();

        await _host.StartAsync();

        var settingsService = _host.Services.GetRequiredService<ISettingsService>();
        await settingsService.LoadAsync();

        var historyService = _host.Services.GetRequiredService<IProjectHistoryService>();
        await historyService.LoadAsync();

        var themeService = _host.Services.GetRequiredService<IThemeService>();
        var themeApplier = _host.Services.GetRequiredService<WpfThemeApplier>();

        themeApplier.Apply(settingsService.Settings.Theme);
        themeService.ApplyTheme(settingsService.Settings.Theme);
        themeService.ThemeChanged += (_, theme) => themeApplier.Apply(theme);

        var mainWindow = _host.Services.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            await _host.StopAsync(TimeSpan.FromSeconds(2));
            _host.Dispose();
        }

        base.OnExit(e);
    }

    private static void ConfigureServices(HostBuilderContext context, IServiceCollection services)
    {
        services.AddInfrastructure();

        services.AddSingleton<WpfThemeApplier>();
        services.AddSingleton<IFileDialogService, WpfFileDialogService>();
        services.AddSingleton<IExternalApplicationService, ExternalApplicationService>();
        services.AddSingleton<MainViewModelNavigator>();
        services.AddSingleton<HomeViewModel>();
        services.AddSingleton<GitHubProjectWizardViewModel>();
        services.AddSingleton<NewProjectWizardViewModel>();
        services.AddSingleton<NewProjectHubViewModel>();
        services.AddSingleton<EditorsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
    }
}
