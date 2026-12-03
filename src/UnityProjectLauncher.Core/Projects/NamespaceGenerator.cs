using System.Text;
using System.Text.RegularExpressions;

namespace UnityProjectLauncher.Core.Projects;

public static partial class NamespaceGenerator
{
    [GeneratedRegex(@"[^A-Za-z0-9_\.]+", RegexOptions.CultureInvariant)]
    private static partial Regex InvalidCharsRegex();

    public static string FromProjectName(string? projectName, string? companyName = null)
    {
        var company = SanitizeSegment(companyName);
        var project = SanitizeSegment(projectName);

        if (string.IsNullOrWhiteSpace(project))
        {
            project = "Project";
        }

        if (char.IsDigit(project[0]))
        {
            project = "_" + project;
        }

        return string.IsNullOrWhiteSpace(company)
            ? project
            : $"{company}.{project}";
    }

    public static bool IsValid(string? value, out string? error)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            error = "Namespace is required.";
            return false;
        }

        var parts = value.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            error = "Namespace is invalid.";
            return false;
        }

        foreach (var part in parts)
        {
            if (!IsValidIdentifier(part))
            {
                error = $"'{part}' is not a valid namespace segment.";
                return false;
            }
        }

        error = null;
        return true;
    }

    private static string SanitizeSegment(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var cleaned = InvalidCharsRegex().Replace(input.Trim(), "_");
        cleaned = cleaned.Trim('_', '.');
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var segment in cleaned.Split('_', StringSplitOptions.RemoveEmptyEntries))
        {
            if (builder.Length > 0)
            {
                builder.Append('_');
            }

            builder.Append(char.ToUpperInvariant(segment[0]));
            if (segment.Length > 1)
            {
                builder.Append(segment[1..]);
            }
        }

        return builder.ToString();
    }

    private static bool IsValidIdentifier(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (!(char.IsLetter(value[0]) || value[0] == '_'))
        {
            return false;
        }

        return value.Skip(1).All(ch => char.IsLetterOrDigit(ch) || ch == '_');
    }
}
