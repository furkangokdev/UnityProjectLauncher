using System.Windows;
using System.Windows.Controls;
using UnityProjectLauncher.App.ViewModels;

namespace UnityProjectLauncher.App.Views;

public partial class EditorsView : UserControl
{
    public EditorsView()
    {
        InitializeComponent();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorsViewModel viewModel &&
            viewModel.InitializeCommand.CanExecute(null))
        {
            await viewModel.InitializeCommand.ExecuteAsync(null);
        }
    }
}
