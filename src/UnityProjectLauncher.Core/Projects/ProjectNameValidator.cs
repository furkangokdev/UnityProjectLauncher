using System.Text.RegularExpressions;

namespace UnityProjectLauncher.Core.Projects;

public static partial class ProjectNameValidator
{
    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_\- ]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidNameRegex();

    public static bool IsValid(string? name, out string? error)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            error = "Project name is required.";
            return false;
        }

        var trimmed = name.Trim();
        if (trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            error = "Project name contains invalid path characters.";
            return false;
        }

        if (!ValidNameRegex().IsMatch(trimmed))
        {
            error = "Use letters, numbers, spaces, underscores or hyphens. Must start with a letter or underscore.";
            return false;
        }

        error = null;
        return true;
    }
}
