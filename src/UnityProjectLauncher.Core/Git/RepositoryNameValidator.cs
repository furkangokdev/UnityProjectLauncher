using System.Text.RegularExpressions;

namespace UnityProjectLauncher.Core.Git;

public static partial class RepositoryNameValidator
{
    [GeneratedRegex(@"^[A-Za-z0-9._-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidNameRegex();

    public static string SuggestFromProjectName(string? projectName)
    {
        if (string.IsNullOrWhiteSpace(projectName))
        {
            return "unity-project";
        }

        var cleaned = Regex.Replace(projectName.Trim(), @"[^A-Za-z0-9._-]+", "-");
        cleaned = cleaned.Trim('-', '.', '_');
        return string.IsNullOrWhiteSpace(cleaned) ? "unity-project" : cleaned;
    }

    public static bool IsValid(string? name, out string? error)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            error = "Repository name is required.";
            return false;
        }

        var trimmed = name.Trim();
        if (trimmed.Length > 100)
        {
            error = "Repository name must be 100 characters or fewer.";
            return false;
        }

        if (!ValidNameRegex().IsMatch(trimmed))
        {
            error = "Use letters, numbers, dots, underscores or hyphens only.";
            return false;
        }

        error = null;
        return true;
    }
}
