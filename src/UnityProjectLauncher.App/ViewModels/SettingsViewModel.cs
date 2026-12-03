using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.App.Services;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Projects;
using UnityProjectLauncher.Core.Unity;

namespace UnityProjectLauncher.App.ViewModels;

public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly IThemeService _themeService;
    private readonly IUnityInstallationService _unityInstallationService;
    private readonly ISettingsService _settingsService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IExternalApplicationService _externalApplicationService;
    private readonly ILogger<SettingsViewModel> _logger;
    private bool _suppressDefaultPersistence;
    private bool _suppressPreferencePersistence;

    public SettingsViewModel(
        IThemeService themeService,
        IUnityInstallationService unityInstallationService,
        ISettingsService settingsService,
        IFileDialogService fileDialogService,
        IExternalApplicationService externalApplicationService,
        ILogger<SettingsViewModel> logger)
    {
        _themeService = themeService;
        _unityInstallationService = unityInstallationService;
        _settingsService = settingsService;
        _fileDialogService = fileDialogService;
        _externalApplicationService = externalApplicationService;
        _logger = logger;
        _isDarkTheme = themeService.CurrentTheme == AppTheme.Dark;
        _activeThemeSummary = BuildSummary(themeService.CurrentTheme);
        _themeService.ThemeChanged += OnThemeChanged;
        LoadPreferencesFromSettings();
    }

    public string Title => "Settings";

    public string Description => "Manage application preferences.";

    public bool IsLightTheme => !IsDarkTheme;

    public ObservableCollection<UnityInstallationItemViewModel> AvailableEditors { get; } = [];

    public IReadOnlyList<GitIgnorePreset> GitIgnorePresets { get; } =
    [
        GitIgnorePreset.UnityStandard,
        GitIgnorePreset.UnityMinimal,
        GitIgnorePreset.UnityWithVisualStudio
    ];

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

    [ObservableProperty]
    private string _defaultGitHubFolder = string.Empty;

    [ObservableProperty]
    private bool _openFolderAfterCreate = true;

    [ObservableProperty]
    private bool _openUnityAfterCreate;

    [ObservableProperty]
    private bool _openRiderAfterCreate;

    [ObservableProperty]
    private bool _openCursorAfterCreate;

    [ObservableProperty]
    private bool _openGitHubAfterCreate;

    [ObservableProperty]
    private GitIgnorePreset _preferredGitIgnorePreset = GitIgnorePreset.UnityStandard;

    [ObservableProperty]
    private bool _enableGitLfsByDefault;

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

    partial void OnDefaultGitHubFolderChanged(string value)
    {
        if (!_suppressPreferencePersistence)
        {
            _ = PersistPreferencesAsync();
        }
    }

    partial void OnOpenFolderAfterCreateChanged(bool value)
    {
        if (!_suppressPreferencePersistence)
        {
            _ = PersistPreferencesAsync();
        }
    }

    partial void OnOpenUnityAfterCreateChanged(bool value)
    {
        if (!_suppressPreferencePersistence)
        {
            _ = PersistPreferencesAsync();
        }
    }

    partial void OnOpenRiderAfterCreateChanged(bool value)
    {
        if (!_suppressPreferencePersistence)
        {
            _ = PersistPreferencesAsync();
        }
    }

    partial void OnOpenCursorAfterCreateChanged(bool value)
    {
        if (!_suppressPreferencePersistence)
        {
            _ = PersistPreferencesAsync();
        }
    }

    partial void OnOpenGitHubAfterCreateChanged(bool value)
    {
        if (!_suppressPreferencePersistence)
        {
            _ = PersistPreferencesAsync();
        }
    }

    partial void OnPreferredGitIgnorePresetChanged(GitIgnorePreset value)
    {
        if (!_suppressPreferencePersistence)
        {
            _ = PersistPreferencesAsync();
        }
    }

    partial void OnEnableGitLfsByDefaultChanged(bool value)
    {
        if (!_suppressPreferencePersistence)
        {
            _ = PersistPreferencesAsync();
        }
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
    private void BrowseGitHubFolder()
    {
        var selected = _fileDialogService.BrowseForFolder(DefaultGitHubFolder);
        if (!string.IsNullOrWhiteSpace(selected))
        {
            DefaultGitHubFolder = selected;
        }
    }

    [RelayCommand]
    private void ResetGitHubFolder()
    {
        DefaultGitHubFolder = ProjectPaths.GetDefaultGitHubProjectsFolder();
    }

    [RelayCommand]
    private void CheckForUpdates() =>
        _externalApplicationService.OpenUrl("https://github.com/furkangokdev/UnityProjectLauncher/releases");

    [RelayCommand]
    private void OpenWingetDocs() =>
        _externalApplicationService.OpenUrl("https://learn.microsoft.com/windows/package-manager/winget/");

    [RelayCommand]
    private async Task LoadEditorsAsync()
    {
        try
        {
            LoadPreferencesFromSettings();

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

    private void LoadPreferencesFromSettings()
    {
        _suppressPreferencePersistence = true;
        try
        {
            var settings = _settingsService.Settings;
            DefaultGitHubFolder = ProjectPaths.ResolveGitHubProjectsFolder(settings.LastGitHubProjectLocation);
            OpenFolderAfterCreate = settings.OpenFolderAfterCreate;
            OpenUnityAfterCreate = settings.OpenUnityAfterCreate;
            OpenRiderAfterCreate = settings.OpenRiderAfterCreate;
            OpenCursorAfterCreate = settings.OpenCursorAfterCreate;
            OpenGitHubAfterCreate = settings.OpenGitHubAfterCreate;
            PreferredGitIgnorePreset = settings.PreferredGitIgnorePreset;
            EnableGitLfsByDefault = settings.EnableGitLfsByDefault;
        }
        finally
        {
            _suppressPreferencePersistence = false;
        }
    }

    private async Task PersistPreferencesAsync()
    {
        try
        {
            var settings = _settingsService.Settings;
            settings.LastGitHubProjectLocation = ProjectPaths.ResolveGitHubProjectsFolder(DefaultGitHubFolder);
            settings.OpenFolderAfterCreate = OpenFolderAfterCreate;
            settings.OpenUnityAfterCreate = OpenUnityAfterCreate;
            settings.OpenRiderAfterCreate = OpenRiderAfterCreate;
            settings.OpenCursorAfterCreate = OpenCursorAfterCreate;
            settings.OpenGitHubAfterCreate = OpenGitHubAfterCreate;
            settings.PreferredGitIgnorePreset = PreferredGitIgnorePreset;
            settings.EnableGitLfsByDefault = EnableGitLfsByDefault;
            await _settingsService.SaveAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist settings preferences.");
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
