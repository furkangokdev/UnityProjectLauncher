using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UnityProjectLauncher.App.ViewModels.Wizard;

namespace UnityProjectLauncher.App.ViewModels;

public enum NewProjectHubMode
{
    Entry = 0,
    FromGitHub = 1,
    FromUnity = 2
}

public sealed partial class NewProjectHubViewModel : ViewModelBase
{
    public NewProjectHubViewModel(
        GitHubProjectWizardViewModel gitHubWizard,
        NewProjectWizardViewModel unityWizard)
    {
        GitHubWizard = gitHubWizard;
        UnityWizard = unityWizard;
        GitHubWizard.ExitRequested += OnWorkflowExitRequested;
        UnityWizard.ExitRequested += OnWorkflowExitRequested;
    }

    public string Title => "New Project";

    public string Description =>
        "Choose how you want to start. GitHub-first clones or generates from a template; Unity-first creates a local project.";

    public GitHubProjectWizardViewModel GitHubWizard { get; }

    public NewProjectWizardViewModel UnityWizard { get; }

    [ObservableProperty] private NewProjectHubMode _mode = NewProjectHubMode.Entry;

    public bool IsEntryMode => Mode == NewProjectHubMode.Entry;
    public bool IsGitHubMode => Mode == NewProjectHubMode.FromGitHub;
    public bool IsUnityMode => Mode == NewProjectHubMode.FromUnity;

    public ViewModelBase? ActiveWorkflow => Mode switch
    {
        NewProjectHubMode.FromGitHub => GitHubWizard,
        NewProjectHubMode.FromUnity => UnityWizard,
        _ => null
    };

    partial void OnModeChanged(NewProjectHubMode value)
    {
        OnPropertyChanged(nameof(IsEntryMode));
        OnPropertyChanged(nameof(IsGitHubMode));
        OnPropertyChanged(nameof(IsUnityMode));
        OnPropertyChanged(nameof(ActiveWorkflow));
    }

    [RelayCommand]
    private void StartFromGitHub()
    {
        GitHubWizard.ResetWizard();
        Mode = NewProjectHubMode.FromGitHub;
    }

    [RelayCommand]
    private void StartFromUnity()
    {
        UnityWizard.ResetWizard();
        Mode = NewProjectHubMode.FromUnity;
    }

    [RelayCommand]
    private void BackToEntry()
    {
        if (GitHubWizard.IsBusy || UnityWizard.IsBusy)
        {
            return;
        }

        Mode = NewProjectHubMode.Entry;
    }

    public void ShowEntry() => Mode = NewProjectHubMode.Entry;

    private void OnWorkflowExitRequested(object? sender, EventArgs e) => ShowEntry();
}
