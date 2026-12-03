using System.Text.RegularExpressions;

namespace UnityProjectLauncher.Core.Projects;

public static partial class UnityProjectVersionReader
{
    [GeneratedRegex(
        @"^\s*m_EditorVersion:\s*(?<version>\S+)",
        RegexOptions.CultureInvariant | RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex EditorVersionRegex();

    public static string? TryReadVersion(string projectVersionFileContents)
    {
        if (string.IsNullOrWhiteSpace(projectVersionFileContents))
        {
            return null;
        }

        var match = EditorVersionRegex().Match(projectVersionFileContents);
        return match.Success ? match.Groups["version"].Value.Trim() : null;
    }
}
