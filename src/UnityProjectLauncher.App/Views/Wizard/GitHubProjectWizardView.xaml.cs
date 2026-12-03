using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using UnityProjectLauncher.App.ViewModels.Wizard;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.App.Views.Wizard;

public partial class GitHubProjectWizardView : UserControl
{
    public GitHubProjectWizardView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is GitHubProjectWizardViewModel viewModel)
        {
            await viewModel.InitializeCommand.ExecuteAsync(null);
        }
    }

    private void OnRepositoryNameLostFocus(object sender, RoutedEventArgs e)
    {
        if (DataContext is GitHubProjectWizardViewModel viewModel)
        {
            viewModel.MarkRepositoryNameEditedCommand.Execute(null);
        }
    }

    private void OnTemplateSourceChecked(object sender, RoutedEventArgs e)
    {
        if (DataContext is GitHubProjectWizardViewModel viewModel)
        {
            viewModel.SourceKind = GitHubWorkflowSourceKind.TemplateRepository;
            if (viewModel.RefreshTemplatesCommand.CanExecute(null))
            {
                _ = viewModel.RefreshTemplatesCommand.ExecuteAsync(null);
            }
        }
    }

    private void OnExistingSourceChecked(object sender, RoutedEventArgs e)
    {
        if (DataContext is GitHubProjectWizardViewModel viewModel)
        {
            viewModel.SourceKind = GitHubWorkflowSourceKind.ExistingRepository;
            if (viewModel.RefreshRepositoriesCommand.CanExecute(null))
            {
                _ = viewModel.RefreshRepositoriesCommand.ExecuteAsync(null);
            }
        }
    }

    private void OnUrlSourceChecked(object sender, RoutedEventArgs e)
    {
        if (DataContext is GitHubProjectWizardViewModel viewModel)
        {
            viewModel.SourceKind = GitHubWorkflowSourceKind.RepositoryUrl;
        }
    }

    private void OnTemplateItemClicked(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is GitHubProjectWizardViewModel viewModel &&
            sender is FrameworkElement { DataContext: GitHubRepositoryItemViewModel item })
        {
            viewModel.SelectedTemplate = item;
        }
    }

    private void OnRepositoryItemClicked(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is GitHubProjectWizardViewModel viewModel &&
            sender is FrameworkElement { DataContext: GitHubRepositoryItemViewModel item })
        {
            viewModel.SelectedRepository = item;
        }
    }
}
