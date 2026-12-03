using CommunityToolkit.Mvvm.ComponentModel;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.App.ViewModels.Wizard;

public sealed partial class GitHubRepositoryItemViewModel : ObservableObject
{
    public GitHubRepositoryItemViewModel(GitHubRepositoryInfo repository, bool isFavorite = false)
    {
        Repository = repository;
        IsFavorite = isFavorite;
    }

    public GitHubRepositoryInfo Repository { get; }

    public string Name => Repository.Name;

    public string Owner => Repository.Owner;

    public string FullName => Repository.FullName;

    public string? Description => Repository.Description;

    public string Url => Repository.Url;

    public string Visibility => Repository.Visibility;

    public bool IsTemplate => Repository.IsTemplate;

    public bool IsFavorite { get; }

    [ObservableProperty]
    private bool _isSelected;

    public string Subtitle
    {
        get
        {
            var bits = new List<string> { Owner, Visibility };
            if (IsFavorite)
            {
                bits.Insert(0, "Favorite");
            }

            if (!string.IsNullOrWhiteSpace(Description))
            {
                bits.Add(Description);
            }

            return string.Join(" · ", bits);
        }
    }
}
