using CommunityToolkit.Mvvm.ComponentModel;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Unity;

namespace UnityProjectLauncher.App.ViewModels;

public sealed partial class UnityInstallationItemViewModel : ViewModelBase
{
    public UnityInstallationItemViewModel(UnityInstallation installation, bool isDefault)
    {
        Installation = installation;
        _isDefault = isDefault;
    }

    public UnityInstallation Installation { get; }

    public string Version => Installation.Version;

    public string InstallationPath => Installation.InstallationPath;

    public string EditorPath => Installation.EditorPath;

    public string AvailabilityLabel => Installation.Availability switch
    {
        UnityAvailabilityStatus.Available => "Available",
        UnityAvailabilityStatus.Incomplete => "Incomplete",
        _ => "Unavailable"
    };

    public string DetectionSourceLabel => Installation.DetectionSource switch
    {
        UnityDetectionSource.UnityHub => "Unity Hub",
        UnityDetectionSource.UnityHubMetadata => "Hub metadata",
        UnityDetectionSource.CommonPath => "Common path",
        UnityDetectionSource.Manual => "Manual",
        _ => Installation.DetectionSource.ToString()
    };

    public string ArchitectureLabel => Installation.Architecture switch
    {
        UnityArchitecture.X64 => "x64",
        UnityArchitecture.X86 => "x86",
        UnityArchitecture.Arm64 => "ARM64",
        _ => "Unknown"
    };

    public bool IsAvailable => Installation.Availability == UnityAvailabilityStatus.Available;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DefaultLabel))]
    private bool _isDefault;

    public string DefaultLabel => IsDefault ? "Default" : string.Empty;

    public bool MatchesPath(string? path) =>
        UnityPathRules.PathsEqual(EditorPath, path) ||
        UnityPathRules.PathsEqual(InstallationPath, path);
}
