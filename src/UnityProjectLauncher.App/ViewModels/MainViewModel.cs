using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace UnityProjectLauncher.App.ViewModels;

public sealed partial class MainViewModel : ViewModelBase
{
    private readonly HomeViewModel _homeViewModel;
    private readonly NewProjectHubViewModel _newProjectHubViewModel;
    private readonly EditorsViewModel _editorsViewModel;
    private readonly SettingsViewModel _settingsViewModel;
    private readonly ILogger<MainViewModel> _logger;

    public MainViewModel(
        HomeViewModel homeViewModel,
        NewProjectHubViewModel newProjectHubViewModel,
        EditorsViewModel editorsViewModel,
        SettingsViewModel settingsViewModel,
        MainViewModelNavigator navigator,
        ILogger<MainViewModel> logger)
    {
        _homeViewModel = homeViewModel;
        _newProjectHubViewModel = newProjectHubViewModel;
        _editorsViewModel = editorsViewModel;
        _settingsViewModel = settingsViewModel;
        _logger = logger;

        navigator.Attach(NavigateTo);

        NavigationItems =
        [
            new NavigationItemViewModel("home", "Dashboard", "\uE80F"),
            new NavigationItemViewModel("new-project", "New Project", "\uE710"),
            new NavigationItemViewModel("editors", "Editors", "\uE74C"),
            new NavigationItemViewModel("settings", "Settings", "\uE713")
        ];

        NavigateTo("home");
    }

    public string ApplicationTitle => "Unity Project Launcher";

    public ObservableCollection<NavigationItemViewModel> NavigationItems { get; }

    [ObservableProperty]
    private ViewModelBase? _currentViewModel;

    [ObservableProperty]
    private string _currentPageTitle = "Dashboard";

    [RelayCommand]
    private void NavigateTo(string key)
    {
        foreach (var item in NavigationItems)
        {
            item.IsSelected = string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase);
        }

        if (string.Equals(key, "new-project", StringComparison.OrdinalIgnoreCase))
        {
            _newProjectHubViewModel.ShowEntry();
        }

        CurrentViewModel = key.ToLowerInvariant() switch
        {
            "new-project" => _newProjectHubViewModel,
            "editors" => _editorsViewModel,
            "settings" => _settingsViewModel,
            _ => _homeViewModel
        };

        CurrentPageTitle = NavigationItems
            .FirstOrDefault(i => i.IsSelected)?.Title ?? "Dashboard";

        _logger.LogDebug("Navigated to {Page}", CurrentPageTitle);
    }
}
