using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using UnityProjectLauncher.App.ViewModels;

namespace UnityProjectLauncher.App.Views;

public partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is HomeViewModel viewModel &&
            viewModel.RefreshSummaryCommand.CanExecute(null))
        {
            await viewModel.RefreshSummaryCommand.ExecuteAsync(null);
        }
    }

    private void OnEditorsMetricClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is HomeViewModel viewModel)
        {
            viewModel.OpenEditorsCommand.Execute(null);
        }
    }
}
