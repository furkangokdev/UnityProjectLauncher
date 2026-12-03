using CommunityToolkit.Mvvm.ComponentModel;

namespace UnityProjectLauncher.App.ViewModels;

public sealed partial class NavigationItemViewModel : ViewModelBase
{
    public NavigationItemViewModel(string key, string title, string iconGlyph)
    {
        Key = key;
        Title = title;
        IconGlyph = iconGlyph;
    }

    public string Key { get; }

    public string Title { get; }

    public string IconGlyph { get; }

    [ObservableProperty]
    private bool _isSelected;
}
