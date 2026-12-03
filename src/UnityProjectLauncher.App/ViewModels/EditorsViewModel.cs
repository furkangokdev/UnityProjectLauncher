using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.App.Services;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Unity;

namespace UnityProjectLauncher.App.ViewModels;

public sealed partial class EditorsViewModel : ViewModelBase
{
    private readonly IUnityInstallationService _unityInstallationService;
    private readonly ISettingsService _settingsService;
    private readonly IFileDialogService _fileDialogService;
    private readonly ILogger<EditorsViewModel> _logger;

    public EditorsViewModel(
        IUnityInstallationService unityInstallationService,
        ISettingsService settingsService,
        IFileDialogService fileDialogService,
        ILogger<EditorsViewModel> logger)
    {
        _unityInstallationService = unityInstallationService;
        _settingsService = settingsService;
        _fileDialogService = fileDialogService;
        _logger = logger;
    }

    public string Title => "Unity Editors";

    public string Description =>
        "Detected Unity Editor installations on this machine.";

    public ObservableCollection<UnityInstallationItemViewModel> Installations { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInstallations))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyPropertyChangedFor(nameof(StatusSummary))]
    private int _installationCount;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private string? _errorMessage;

    public bool HasInstallations => InstallationCount > 0;

    public bool IsEmpty => !IsBusy && InstallationCount == 0;

    public string StatusSummary => InstallationCount switch
    {
        0 => "No editors detected",
        1 => "1 editor detected",
        _ => $"{InstallationCount} editors detected"
    };

    public string EmptyStateTitle => "No Unity Editors found";

    public string EmptyStateDescription =>
        "Install an editor through Unity Hub, or browse to an existing Unity.exe.";

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsEmpty));
    }

    [RelayCommand]
    private async Task InitializeAsync()
    {
        if (Installations.Count > 0 || IsBusy)
        {
            return;
        }

        await RefreshAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = "Scanning for Unity Editors…";

        try
        {
            var detected = await _unityInstallationService.DetectInstalledEditorsAsync();
            ReplaceInstallations(detected);
            StatusMessage = StatusSummary;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to detect Unity Editors.");
            ErrorMessage = "Unable to scan for Unity Editors. Check folder permissions and try again.";
            StatusMessage = null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task BrowseAndAddAsync()
    {
        var path = _fileDialogService.BrowseForUnityEditor();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        await AddEditorAsync(path);
    }

    [RelayCommand]
    private async Task AddEditorAsync(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            await BrowseAndAddAsync();
            return;
        }

        ErrorMessage = null;
        StatusMessage = "Validating Unity Editor…";

        try
        {
            var installation = await _unityInstallationService.AddManualInstallationAsync(path);
            await RefreshAsync();

            var item = Installations.FirstOrDefault(i => i.MatchesPath(installation.EditorPath));
            StatusMessage = item is not null
                ? $"Added Unity {item.Version}."
                : "Unity Editor added.";
        }
        catch (InvalidOperationException ex)
        {
            ErrorMessage = ex.Message;
            StatusMessage = null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add manual Unity Editor at {Path}", path);
            ErrorMessage = "Failed to add the selected Unity Editor.";
            StatusMessage = null;
        }
    }

    [RelayCommand]
    private async Task SetAsDefaultAsync(UnityInstallationItemViewModel? item)
    {
        if (item is null || !item.IsAvailable)
        {
            return;
        }

        _settingsService.Settings.DefaultUnityEditorPath = item.EditorPath;
        await _settingsService.SaveAsync();

        foreach (var installation in Installations)
        {
            installation.IsDefault = installation.MatchesPath(item.EditorPath);
        }

        StatusMessage = $"Default editor set to Unity {item.Version}.";
    }

    private void ReplaceInstallations(IReadOnlyList<UnityInstallation> detected)
    {
        var defaultPath = _settingsService.Settings.DefaultUnityEditorPath;
        Installations.Clear();

        foreach (var installation in detected)
        {
            var isDefault = UnityPathRules.PathsEqual(installation.EditorPath, defaultPath);
            Installations.Add(new UnityInstallationItemViewModel(installation, isDefault));
        }

        // If default points to a missing editor, clear it quietly.
        if (!string.IsNullOrWhiteSpace(defaultPath) &&
            Installations.All(i => !i.IsDefault) &&
            detected.Count > 0)
        {
            var preferred = detected.FirstOrDefault(i => i.Availability == UnityAvailabilityStatus.Available);
            if (preferred is not null)
            {
                _settingsService.Settings.DefaultUnityEditorPath = preferred.EditorPath;
                _ = _settingsService.SaveAsync();
                var match = Installations.FirstOrDefault(i => i.MatchesPath(preferred.EditorPath));
                if (match is not null)
                {
                    match.IsDefault = true;
                }
            }
        }

        InstallationCount = Installations.Count;
    }
}
