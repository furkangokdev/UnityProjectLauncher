using System.Text.RegularExpressions;

namespace UnityProjectLauncher.Core.Git;

public static partial class ProcessLogRedactor
{
    [GeneratedRegex(
        @"(?i)(\b(token|password|authorization|auth|secret)\b\s*[=:]\s*)\S+|\b(gho_|ghp_|github_pat_)[A-Za-z0-9_]+")]
    private static partial Regex SensitiveRegex();

    public static string Redact(string? line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return string.Empty;
        }

        return SensitiveRegex().Replace(line, match =>
        {
            if (match.Groups[1].Success)
            {
                return match.Groups[1].Value + "[REDACTED]";
            }

            if (match.Groups[3].Success)
            {
                return match.Groups[3].Value + "[REDACTED]";
            }

            return "[REDACTED]";
        });
    }
}
