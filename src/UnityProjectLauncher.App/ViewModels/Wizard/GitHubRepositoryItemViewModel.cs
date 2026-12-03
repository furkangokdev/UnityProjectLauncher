using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.App.ViewModels.Wizard;

public sealed class GitHubRepositoryItemViewModel
{
    public GitHubRepositoryItemViewModel(GitHubRepositoryInfo repository)
    {
        Repository = repository;
    }

    public GitHubRepositoryInfo Repository { get; }

    public string Name => Repository.Name;

    public string Owner => Repository.Owner;

    public string FullName => Repository.FullName;

    public string? Description => Repository.Description;

    public string Url => Repository.Url;

    public string Visibility => Repository.Visibility;

    public bool IsTemplate => Repository.IsTemplate;

    public string Subtitle =>
        string.IsNullOrWhiteSpace(Description)
            ? $"{Owner} · {Visibility}"
            : $"{Owner} · {Visibility} · {Description}";
}
