using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Git;

public sealed class GitHubTemplateService : IGitHubTemplateService
{
    private readonly GitHubCliExecutor _cli;
    private readonly IGitHubRepositoryService _repositoryService;
    private readonly IGitHubService _gitHubService;

    public GitHubTemplateService(
        IProcessRunner processRunner,
        IGitHubRepositoryService repositoryService,
        IGitHubService gitHubService,
        ILogger<GitHubTemplateService> logger)
    {
        _cli = new GitHubCliExecutor(processRunner, logger);
        _repositoryService = repositoryService;
        _gitHubService = gitHubService;
    }

    public async Task<IReadOnlyList<GitHubRepositoryInfo>> ListTemplateRepositoriesAsync(
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var owned = await _repositoryService.ListRepositoriesAsync(null, cancellationToken).ConfigureAwait(false);
        var templates = owned.Where(r => r.IsTemplate).ToList();

        // Broader discovery of templates the user can access via search.
        var searchArgs = new List<string>
        {
            "search", "repos",
            "--limit", "50",
            "--json", "name,description,url,isPrivate,owner,isTemplate",
            "is:template"
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            searchArgs.Add(search.Trim());
        }

        var searchResult = await _cli.RunAsync(searchArgs, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (searchResult.Succeeded)
        {
            foreach (var repo in GitHubRepositoryService.ParseRepositoryList(searchResult.StandardOutput))
            {
                if (templates.Any(t => string.Equals(t.FullName, repo.FullName, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                templates.Add(new GitHubRepositoryInfo
                {
                    Name = repo.Name,
                    Owner = repo.Owner,
                    FullName = repo.FullName,
                    Description = repo.Description,
                    Url = repo.Url,
                    CloneUrl = repo.CloneUrl,
                    IsPrivate = repo.IsPrivate,
                    IsTemplate = true
                });
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            return templates
                .Where(t =>
                    t.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    t.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (t.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        return templates
            .OrderBy(t => t.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<string> CreateRepositoryFromTemplateAsync(
        string templateFullName,
        GitSetupOptions destination,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(templateFullName) || !templateFullName.Contains('/'))
        {
            throw new InvalidOperationException("Template repository must be specified as owner/name.");
        }

        if (!RepositoryNameValidator.IsValid(destination.RepositoryName, out var nameError))
        {
            throw new InvalidOperationException(nameError);
        }

        var user = await _gitHubService.GetAuthenticatedUserAsync(cancellationToken).ConfigureAwait(false)
                   ?? throw new InvalidOperationException("GitHub authentication is required.");

        // Destination owner defaults to authenticated user. Organization create uses owner/name form when provided.
        var destinationOwner = string.IsNullOrWhiteSpace(GetDestinationOwner(destination))
            ? user
            : GetDestinationOwner(destination)!;
        var destinationName = destination.RepositoryName.Trim();
        var fullDestination = $"{destinationOwner}/{destinationName}";

        var available = await _repositoryService
            .CheckRepositoryAvailabilityAsync(destinationOwner, destinationName, cancellationToken)
            .ConfigureAwait(false);

        if (!available)
        {
            if (destination.ConfirmOverwriteRemote)
            {
                var existing = await _repositoryService
                    .GetRepositoryAsync(destinationOwner, destinationName, cancellationToken)
                    .ConfigureAwait(false);
                if (existing is not null)
                {
                    return existing.Url;
                }
            }

            throw new InvalidOperationException(
                $"A GitHub repository named '{destinationName}' already exists for '{destinationOwner}'.");
        }

        var args = new List<string>
        {
            "repo", "create", fullDestination,
            "--template", templateFullName.Trim(),
            destination.Visibility == GitHubVisibility.Private ? "--private" : "--public"
        };

        if (!string.IsNullOrWhiteSpace(destination.Description))
        {
            args.Add("--description");
            args.Add(destination.Description.Trim());
        }

        // Do not pass --clone; cloning is handled by IRepositoryCloneService for clearer progress/retry.
        var create = await _cli.RunAsync(args, cancellationToken: cancellationToken, timeout: TimeSpan.FromMinutes(3))
            .ConfigureAwait(false);
        _cli.EnsureSuccess(create, "gh repo create --template");

        var created = await _repositoryService
            .GetRepositoryAsync(destinationOwner, destinationName, cancellationToken)
            .ConfigureAwait(false);

        return created?.Url ?? $"https://github.com/{fullDestination}";
    }

    private static string? GetDestinationOwner(GitSetupOptions destination) =>
        string.IsNullOrWhiteSpace(destination.DestinationOwner)
            ? null
            : destination.DestinationOwner.Trim();
}
