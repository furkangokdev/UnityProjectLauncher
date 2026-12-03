using System.Windows;
using System.Windows.Controls;
using UnityProjectLauncher.App.ViewModels.Wizard;

namespace UnityProjectLauncher.App.Views.Wizard;

public partial class NewProjectWizardView : UserControl
{
    public NewProjectWizardView()
    {
        InitializeComponent();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is NewProjectWizardViewModel viewModel &&
            viewModel.InitializeCommand.CanExecute(null))
        {
            await viewModel.InitializeCommand.ExecuteAsync(null);
        }
    }

    private void OnNamespaceLostFocus(object sender, RoutedEventArgs e)
    {
        if (DataContext is NewProjectWizardViewModel viewModel)
        {
            viewModel.MarkNamespaceEditedCommand.Execute(null);
        }
    }

    private void OnRepositoryNameLostFocus(object sender, RoutedEventArgs e)
    {
        if (DataContext is NewProjectWizardViewModel viewModel)
        {
            viewModel.MarkRepositoryNameEditedCommand.Execute(null);
        }
    }
}
