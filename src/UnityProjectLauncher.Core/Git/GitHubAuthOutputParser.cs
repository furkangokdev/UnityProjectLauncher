using System.Text.RegularExpressions;

namespace UnityProjectLauncher.Core.Git;

public static partial class GitHubAuthOutputParser
{
    [GeneratedRegex(
        @"(?i)one-time code(?:\s*\(([A-Z0-9]{4}-[A-Z0-9]{4})\)|\s*:\s*([A-Z0-9]{4}-[A-Z0-9]{4}))",
        RegexOptions.CultureInvariant)]
    private static partial Regex DeviceCodeRegex();

    [GeneratedRegex(
        @"https://(?:github\.com/login/device|docs\.github\.com/\S*|[\w.-]+/login/device)[^\s\]]*",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex VerificationUrlRegex();

    [GeneratedRegex(@"(?i)press enter", RegexOptions.CultureInvariant)]
    private static partial Regex PressEnterRegex();

    public static bool TryParseDeviceCode(string? line, out string? code)
    {
        code = null;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        var match = DeviceCodeRegex().Match(line);
        if (!match.Success)
        {
            return false;
        }

        code = (match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value)
            .ToUpperInvariant();
        return true;
    }

    public static bool TryParseVerificationUrl(string? line, out string? url)
    {
        url = null;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        var match = VerificationUrlRegex().Match(line);
        if (!match.Success)
        {
            return false;
        }

        url = match.Value.TrimEnd('.', ',', ';', ')', ']');
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    public static bool IsPressEnterPrompt(string? line) =>
        !string.IsNullOrWhiteSpace(line) && PressEnterRegex().IsMatch(line);
}
