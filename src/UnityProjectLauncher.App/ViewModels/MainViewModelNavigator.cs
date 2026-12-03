namespace UnityProjectLauncher.App.ViewModels;

/// <summary>
/// Breaks the circular dependency between MainViewModel and child view models
/// while keeping navigation commands available from child views.
/// </summary>
public sealed class MainViewModelNavigator
{
    private Action<string>? _navigate;

    public void Attach(Action<string> navigate) => _navigate = navigate;

    public void NavigateToSettings() => _navigate?.Invoke("settings");

    public void NavigateToDashboard() => _navigate?.Invoke("home");

    public void NavigateToEditors() => _navigate?.Invoke("editors");

    public void NavigateToNewProject() => _navigate?.Invoke("new-project");
}
