using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Git;

public sealed class GitHubRepositoryService : IGitHubRepositoryService
{
    private readonly GitHubCliExecutor _cli;
    private readonly IGitHubService _gitHubService;
    private readonly ILogger<GitHubRepositoryService> _logger;

    public GitHubRepositoryService(
        IProcessRunner processRunner,
        IGitHubService gitHubService,
        ILogger<GitHubRepositoryService> logger)
    {
        _cli = new GitHubCliExecutor(processRunner, logger);
        _gitHubService = gitHubService;
        _logger = logger;
    }

    public async Task<string?> GetReadmePreviewAsync(
        string fullName,
        int maxLines = 40,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return null;
        }

        var result = await _cli.RunAsync(
            ["api", $"repos/{fullName.Trim()}/readme", "--jq", ".content"],
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded || string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            return null;
        }

        try
        {
            var base64 = result.StandardOutput.Trim().Replace("\n", string.Empty).Replace("\r", string.Empty);
            var bytes = Convert.FromBase64String(base64);
            var text = Encoding.UTF8.GetString(bytes);
            var lines = text.Replace("\r\n", "\n").Split('\n');
            if (lines.Length <= maxLines)
            {
                return text.Trim();
            }

            return string.Join('\n', lines.Take(maxLines)).Trim() + "\n…";
        }
        catch (Exception ex) when (ex is FormatException or DecoderFallbackException)
        {
            _logger.LogDebug(ex, "Unable to decode README for {Repository}", fullName);
            return null;
        }
    }

    public async Task<IReadOnlyList<GitHubRepositoryInfo>> ListRepositoriesAsync(
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _cli.RunAsync(
            [
                "repo", "list",
                "--limit", "100",
                "--json", "name,description,url,isPrivate,isTemplate,owner,visibility"
            ],
            cancellationToken: cancellationToken).ConfigureAwait(false);

        _cli.EnsureSuccess(result, "gh repo list");
        var repos = ParseRepositoryList(result.StandardOutput);

        if (string.IsNullOrWhiteSpace(search))
        {
            return repos;
        }

        var term = search.Trim();
        return repos
            .Where(r =>
                r.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (r.Description?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();
    }

    public async Task<IReadOnlyList<string>> ListOwnerLoginsAsync(CancellationToken cancellationToken = default)
    {
        var user = await _gitHubService.GetAuthenticatedUserAsync(cancellationToken).ConfigureAwait(false);
        var owners = new List<string>();
        if (!string.IsNullOrWhiteSpace(user))
        {
            owners.Add(user);
        }

        // Prefer organizations where the user can create repositories.
        var orgs = await _cli.RunAsync(
            ["api", "user/memberships/orgs?per_page=100", "--jq", ".[].organization.login"],
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (!orgs.Succeeded)
        {
            orgs = await _cli.RunAsync(
                ["api", "user/orgs", "--jq", ".[].login"],
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        if (orgs.Succeeded && !string.IsNullOrWhiteSpace(orgs.StandardOutput))
        {
            owners.AddRange(
                orgs.StandardOutput
                    .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Where(o => !string.IsNullOrWhiteSpace(o) &&
                                !owners.Contains(o, StringComparer.OrdinalIgnoreCase))
                    .OrderBy(o => o, StringComparer.OrdinalIgnoreCase));
        }

        return owners;
    }

    public async Task<GitHubRepositoryInfo?> GetRepositoryAsync(
        string owner,
        string name,
        CancellationToken cancellationToken = default)
    {
        var result = await _cli.RunAsync(
            [
                "repo", "view", $"{owner}/{name}",
                "--json", "name,description,url,isPrivate,isTemplate,owner,visibility"
            ],
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (!result.Succeeded)
        {
            return null;
        }

        return ParseSingleRepository(result.StandardOutput);
    }

    public Task<bool> CheckRepositoryAvailabilityAsync(
        string owner,
        string repositoryName,
        CancellationToken cancellationToken = default) =>
        _gitHubService.CheckRepositoryAvailabilityAsync(owner, repositoryName, cancellationToken);

    public static IReadOnlyList<GitHubRepositoryInfo> ParseRepositoryList(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            var single = ParseRepositoryElement(document.RootElement);
            return single is null ? [] : [single];
        }

        var list = new List<GitHubRepositoryInfo>();
        foreach (var element in document.RootElement.EnumerateArray())
        {
            var repo = ParseRepositoryElement(element);
            if (repo is not null)
            {
                list.Add(repo);
            }
        }

        return list;
    }

    public static GitHubRepositoryInfo? ParseSingleRepository(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        using var document = JsonDocument.Parse(json);
        return ParseRepositoryElement(document.RootElement);
    }

    private static GitHubRepositoryInfo? ParseRepositoryElement(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var name = element.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var owner = string.Empty;
        if (element.TryGetProperty("owner", out var ownerProp))
        {
            owner = ownerProp.ValueKind == JsonValueKind.Object && ownerProp.TryGetProperty("login", out var login)
                ? login.GetString() ?? string.Empty
                : ownerProp.GetString() ?? string.Empty;
        }

        var url = element.TryGetProperty("url", out var urlProp) ? urlProp.GetString() : null;
        url ??= string.IsNullOrWhiteSpace(owner) ? null : $"https://github.com/{owner}/{name}";

        var isPrivate = element.TryGetProperty("isPrivate", out var privateProp) && privateProp.GetBoolean();
        if (!isPrivate &&
            element.TryGetProperty("visibility", out var visibilityProp) &&
            string.Equals(visibilityProp.GetString(), "PRIVATE", StringComparison.OrdinalIgnoreCase))
        {
            isPrivate = true;
        }

        var isTemplate = element.TryGetProperty("isTemplate", out var templateProp) && templateProp.GetBoolean();
        var description = element.TryGetProperty("description", out var descriptionProp)
            ? descriptionProp.GetString()
            : null;

        return new GitHubRepositoryInfo
        {
            Name = name,
            Owner = owner,
            FullName = string.IsNullOrWhiteSpace(owner) ? name : $"{owner}/{name}",
            Description = description,
            Url = url ?? string.Empty,
            CloneUrl = url is null ? null : url.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? url : url + ".git",
            IsPrivate = isPrivate,
            IsTemplate = isTemplate
        };
    }
}
