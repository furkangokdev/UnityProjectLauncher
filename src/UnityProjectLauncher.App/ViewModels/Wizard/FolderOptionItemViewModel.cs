using CommunityToolkit.Mvvm.ComponentModel;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.App.ViewModels.Wizard;

public sealed partial class FolderOptionItemViewModel : ObservableObject
{
    public FolderOptionItemViewModel(ProjectFolderOption option)
    {
        Option = option;
        _isEnabled = option.IsEnabled;
    }

    public ProjectFolderOption Option { get; }

    public string RelativePath => Option.RelativePath;

    public string DisplayName => Option.DisplayName;

    public bool IsCustom => Option.IsCustom;

    [ObservableProperty]
    private bool _isEnabled;

    partial void OnIsEnabledChanged(bool value) => Option.IsEnabled = value;

    public ProjectFolderOption ToModel() => Option;
}
