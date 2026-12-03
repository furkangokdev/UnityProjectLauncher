using System.Windows;
using System.Windows.Controls;
using UnityProjectLauncher.App.ViewModels;

namespace UnityProjectLauncher.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is SettingsViewModel viewModel &&
            viewModel.LoadEditorsCommand.CanExecute(null))
        {
            await viewModel.LoadEditorsCommand.ExecuteAsync(null);
        }
    }
}
