using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UnityProjectLauncher.App.Services;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.App.ViewModels;

public sealed partial class ProjectHistoryItemViewModel : ViewModelBase
{
    private readonly IExternalApplicationService _externalApplicationService;
    private readonly Action<ProjectHistoryEntry>? _retryGitHub;

    public ProjectHistoryItemViewModel(
        ProjectHistoryEntry entry,
        IExternalApplicationService externalApplicationService,
        Action<ProjectHistoryEntry>? retryGitHub = null)
    {
        Entry = entry;
        _externalApplicationService = externalApplicationService;
        _retryGitHub = retryGitHub;
    }

    public ProjectHistoryEntry Entry { get; }

    public string ProjectName => Entry.ProjectName;

    public string UnityVersion => Entry.UnityVersion;

    public string Template => Entry.Template;

    public string ProjectPath => Entry.ProjectPath;

    public string? RepositoryUrl => Entry.RepositoryUrl;

    public string SyncStatus => Entry.LastSynchronizationStatus ?? "Unknown";

    public bool CanOpenGitHub => !string.IsNullOrWhiteSpace(Entry.RepositoryUrl);

    public bool CanRetryGitHub =>
        Entry.GitHubEnabled &&
        !string.Equals(Entry.LastSynchronizationStatus, "Synced", StringComparison.OrdinalIgnoreCase);

    [RelayCommand]
    private void OpenFolder() => _externalApplicationService.OpenFolder(Entry.ProjectPath);

    [RelayCommand]
    private void OpenGitHub()
    {
        if (!string.IsNullOrWhiteSpace(Entry.RepositoryUrl))
        {
            _externalApplicationService.OpenUrl(Entry.RepositoryUrl);
        }
    }

    [RelayCommand]
    private void RetryGitHub() => _retryGitHub?.Invoke(Entry);
}
