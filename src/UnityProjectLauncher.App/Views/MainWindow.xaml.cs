using System.Windows;
using UnityProjectLauncher.App.ViewModels;

namespace UnityProjectLauncher.App.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
