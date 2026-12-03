using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.App.Services;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.App.ViewModels;

public sealed partial class HomeViewModel : ViewModelBase
{
    private readonly IThemeService _themeService;
    private readonly IUnityInstallationService _unityInstallationService;
    private readonly IProjectHistoryService _projectHistoryService;
    private readonly IGitHubSetupService _gitHubSetupService;
    private readonly IExternalApplicationService _externalApplicationService;
    private readonly MainViewModelNavigator _navigator;
    private readonly ILogger<HomeViewModel> _logger;

    public HomeViewModel(
        IThemeService themeService,
        IUnityInstallationService unityInstallationService,
        IProjectHistoryService projectHistoryService,
        IGitHubSetupService gitHubSetupService,
        IExternalApplicationService externalApplicationService,
        MainViewModelNavigator navigator,
        ILogger<HomeViewModel> logger)
    {
        _themeService = themeService;
        _unityInstallationService = unityInstallationService;
        _projectHistoryService = projectHistoryService;
        _gitHubSetupService = gitHubSetupService;
        _externalApplicationService = externalApplicationService;
        _navigator = navigator;
        _logger = logger;
        _currentThemeLabel = FormatTheme(themeService.CurrentTheme);
        _themeService.ThemeChanged += OnThemeChanged;
    }

    public string Title => "Dashboard";

    public string Description =>
        "Create, configure, and launch Unity projects from one place.";

    public string StatusLabel => "Ready";

    public string EmptyStateTitle => "No projects yet";

    public string EmptyStateDescription =>
        "Create a project with the New Project wizard to see it here.";

    public ObservableCollection<ProjectHistoryItemViewModel> RecentProjects { get; } = [];

    [ObservableProperty]
    private string _currentThemeLabel;

    [ObservableProperty]
    private string _editorCountLabel = "—";

    [ObservableProperty]
    private string _projectCountLabel = "0";

    [ObservableProperty]
    private bool _hasRecentProjects;

    [ObservableProperty]
    private string? _statusMessage;

    [RelayCommand]
    private void OpenSettings() => _navigator.NavigateToSettings();

    [RelayCommand]
    private void OpenEditors() => _navigator.NavigateToEditors();

    [RelayCommand]
    private void OpenNewProject() => _navigator.NavigateToNewProject();

    [RelayCommand]
    private async Task RefreshSummaryAsync()
    {
        try
        {
            var editors = await _unityInstallationService.DetectInstalledEditorsAsync();
            var available = editors.Count(e => e.Availability == UnityAvailabilityStatus.Available);
            EditorCountLabel = available.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to refresh editor summary.");
            EditorCountLabel = "—";
        }

        try
        {
            await _projectHistoryService.LoadAsync();
            RecentProjects.Clear();
            foreach (var entry in _projectHistoryService.Entries.Take(8))
            {
                RecentProjects.Add(new ProjectHistoryItemViewModel(
                    entry,
                    _externalApplicationService,
                    RetryGitHubSetup));
            }

            HasRecentProjects = RecentProjects.Count > 0;
            ProjectCountLabel = _projectHistoryService.Entries.Count.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to refresh project history.");
            HasRecentProjects = false;
            ProjectCountLabel = "0";
        }
    }

    private async void RetryGitHubSetup(ProjectHistoryEntry entry)
    {
        try
        {
            StatusMessage = $"Retrying GitHub setup for {entry.ProjectName}…";
            var options = new GitSetupOptions
            {
                EnableGit = true,
                EnableGitHub = true,
                RepositoryName = entry.ProjectName,
                Visibility = string.Equals(entry.RepositoryVisibility, "Public", StringComparison.OrdinalIgnoreCase)
                    ? GitHubVisibility.Public
                    : GitHubVisibility.Private,
                DefaultBranch = string.IsNullOrWhiteSpace(entry.BranchName) ? "main" : entry.BranchName,
                ConfirmOverwriteRemote = true
            };

            var result = await _gitHubSetupService.SetupAsync(entry.ProjectPath, options);
            entry.GitEnabled = result.LocalGitSucceeded;
            entry.GitHubEnabled = true;
            entry.RepositoryUrl = result.RepositoryUrl;
            entry.BranchName = result.BranchName ?? options.DefaultBranch;
            entry.LastSynchronizationStatus = result.SyncStatus;
            await _projectHistoryService.UpdateAsync(entry);
            StatusMessage = result.Succeeded
                ? $"GitHub sync succeeded for {entry.ProjectName}."
                : result.ErrorMessage;
            await RefreshSummaryAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "GitHub retry failed.");
            StatusMessage = ex.Message;
        }
    }

    private void OnThemeChanged(object? sender, AppTheme theme)
    {
        CurrentThemeLabel = FormatTheme(theme);
    }

    private static string FormatTheme(AppTheme theme) =>
        theme == AppTheme.Dark ? "Dark" : "Light";
}
