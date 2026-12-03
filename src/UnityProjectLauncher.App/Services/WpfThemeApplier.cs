using System.Windows;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.App.Services;

public sealed class WpfThemeApplier
{
    public void Apply(AppTheme theme)
    {
        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        var themeUri = theme switch
        {
            AppTheme.Dark => new Uri("Themes/DarkTheme.xaml", UriKind.Relative),
            _ => new Uri("Themes/LightTheme.xaml", UriKind.Relative)
        };

        var dictionaries = app.Resources.MergedDictionaries;

        for (var i = dictionaries.Count - 1; i >= 0; i--)
        {
            var source = dictionaries[i].Source?.OriginalString;
            if (source is "Themes/LightTheme.xaml" or "Themes/DarkTheme.xaml")
            {
                dictionaries.RemoveAt(i);
            }
        }

        dictionaries.Insert(0, new ResourceDictionary { Source = themeUri });
    }
}
