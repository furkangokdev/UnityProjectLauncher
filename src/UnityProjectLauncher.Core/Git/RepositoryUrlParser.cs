using System.Text.RegularExpressions;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Git;

public static partial class RepositoryUrlParser
{
    [GeneratedRegex(
        @"^(?:https?://)?(?:www\.)?github\.com[/:](?<owner>[A-Za-z0-9_.-]+)/(?<name>[A-Za-z0-9_.-]+?)(?:\.git)?/?$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex HttpsOrSshWebRegex();

    [GeneratedRegex(
        @"^git@github\.com:(?<owner>[A-Za-z0-9_.-]+)/(?<name>[A-Za-z0-9_.-]+?)(?:\.git)?$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SshRegex();

    [GeneratedRegex(
        @"^(?<owner>[A-Za-z0-9_.-]+)/(?<name>[A-Za-z0-9_.-]+)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex OwnerNameRegex();

    public static bool TryParse(string? input, out RepositoryReference? reference, out string? error)
    {
        reference = null;
        error = null;

        if (string.IsNullOrWhiteSpace(input))
        {
            error = "Repository URL or owner/name is required.";
            return false;
        }

        var trimmed = input.Trim();
        var match = HttpsOrSshWebRegex().Match(trimmed);
        if (!match.Success)
        {
            match = SshRegex().Match(trimmed);
        }

        if (!match.Success)
        {
            match = OwnerNameRegex().Match(trimmed);
        }

        if (!match.Success)
        {
            error = "Enter a GitHub URL or owner/name (for example https://github.com/org/repo).";
            return false;
        }

        var owner = match.Groups["owner"].Value;
        var name = match.Groups["name"].Value.TrimEnd('/');
        if (name.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^4];
        }

        if (!RepositoryNameValidator.IsValid(name, out var nameError))
        {
            error = nameError;
            return false;
        }

        reference = new RepositoryReference
        {
            Owner = owner,
            Name = name,
            OriginalInput = trimmed
        };
        return true;
    }
}
