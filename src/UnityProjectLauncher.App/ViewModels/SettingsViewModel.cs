using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Unity;

namespace UnityProjectLauncher.App.ViewModels;

public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly IThemeService _themeService;
    private readonly IUnityInstallationService _unityInstallationService;
    private readonly ISettingsService _settingsService;
    private readonly ILogger<SettingsViewModel> _logger;
    private bool _suppressDefaultPersistence;

    public SettingsViewModel(
        IThemeService themeService,
        IUnityInstallationService unityInstallationService,
        ISettingsService settingsService,
        ILogger<SettingsViewModel> logger)
    {
        _themeService = themeService;
        _unityInstallationService = unityInstallationService;
        _settingsService = settingsService;
        _logger = logger;
        _isDarkTheme = themeService.CurrentTheme == AppTheme.Dark;
        _activeThemeSummary = BuildSummary(themeService.CurrentTheme);
        _themeService.ThemeChanged += OnThemeChanged;
    }

    public string Title => "Settings";

    public string Description => "Manage application preferences.";

    public bool IsLightTheme => !IsDarkTheme;

    public ObservableCollection<UnityInstallationItemViewModel> AvailableEditors { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLightTheme))]
    [NotifyPropertyChangedFor(nameof(ActiveThemeSummary))]
    private bool _isDarkTheme;

    [ObservableProperty]
    private string _activeThemeSummary;

    [ObservableProperty]
    private UnityInstallationItemViewModel? _selectedDefaultEditor;

    [ObservableProperty]
    private string _defaultEditorSummary = "No default editor selected.";

    [ObservableProperty]
    private bool _hasAvailableEditors;

    partial void OnIsDarkThemeChanged(bool value)
    {
        var theme = value ? AppTheme.Dark : AppTheme.Light;
        ActiveThemeSummary = BuildSummary(theme);

        if (_themeService.CurrentTheme == theme)
        {
            return;
        }

        _ = _themeService.SetThemeAsync(theme);
    }

    partial void OnSelectedDefaultEditorChanged(UnityInstallationItemViewModel? value)
    {
        if (_suppressDefaultPersistence)
        {
            return;
        }

        _ = PersistDefaultEditorAsync(value);
    }

    [RelayCommand]
    private Task UseLightThemeAsync()
    {
        IsDarkTheme = false;
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task UseDarkThemeAsync()
    {
        IsDarkTheme = true;
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task ToggleThemeAsync()
    {
        IsDarkTheme = !IsDarkTheme;
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task LoadEditorsAsync()
    {
        try
        {
            var installations = await _unityInstallationService.DetectInstalledEditorsAsync();
            var available = installations
                .Where(i => i.Availability == UnityAvailabilityStatus.Available)
                .ToArray();

            var defaultPath = _settingsService.Settings.DefaultUnityEditorPath;

            _suppressDefaultPersistence = true;
            AvailableEditors.Clear();

            foreach (var installation in available)
            {
                var isDefault = UnityPathRules.PathsEqual(installation.EditorPath, defaultPath);
                AvailableEditors.Add(new UnityInstallationItemViewModel(installation, isDefault));
            }

            HasAvailableEditors = AvailableEditors.Count > 0;
            SelectedDefaultEditor = AvailableEditors.FirstOrDefault(i => i.IsDefault)
                                    ?? AvailableEditors.FirstOrDefault();

            DefaultEditorSummary = SelectedDefaultEditor is null
                ? "No available Unity Editors detected."
                : $"Default: Unity {SelectedDefaultEditor.Version}";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load editors for settings.");
            HasAvailableEditors = false;
            DefaultEditorSummary = "Unable to load Unity Editors.";
        }
        finally
        {
            _suppressDefaultPersistence = false;
        }
    }

    private async Task PersistDefaultEditorAsync(UnityInstallationItemViewModel? value)
    {
        if (value is null)
        {
            return;
        }

        foreach (var editor in AvailableEditors)
        {
            editor.IsDefault = ReferenceEquals(editor, value);
        }

        _settingsService.Settings.DefaultUnityEditorPath = value.EditorPath;
        await _settingsService.SaveAsync();
        DefaultEditorSummary = $"Default: Unity {value.Version}";
    }

    private void OnThemeChanged(object? sender, AppTheme theme)
    {
        var isDark = theme == AppTheme.Dark;
        if (IsDarkTheme != isDark)
        {
            IsDarkTheme = isDark;
        }
        else
        {
            ActiveThemeSummary = BuildSummary(theme);
        }
    }

    private static string BuildSummary(AppTheme theme) =>
        theme == AppTheme.Dark
            ? "Dark theme is active."
            : "Light theme is active.";
}
