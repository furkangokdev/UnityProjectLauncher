using System.Text.RegularExpressions;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Unity;

public static partial class UnityVersionParser
{
    [GeneratedRegex(
        @"^(?<major>\d+)\.(?<minor>\d+)\.(?<patch>\d+)(?<type>[abcfpx])?(?<build>\d+)?(?<suffix>.*)?$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex VersionRegex();

    [GeneratedRegex(
        @"^(?<version>\d+\.\d+\.\d+[abcfpx]?\d*)(?<arch>-x86_64|-x64|-win32|-x86|-arm64)?$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex FolderNameRegex();

    public static bool TryParse(string? input, out string version)
    {
        version = string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var trimmed = input.Trim();
        var folderMatch = FolderNameRegex().Match(trimmed);
        if (folderMatch.Success)
        {
            version = folderMatch.Groups["version"].Value;
            return VersionRegex().IsMatch(version);
        }

        if (VersionRegex().IsMatch(trimmed))
        {
            version = trimmed;
            return true;
        }

        return false;
    }

    public static UnityArchitecture ParseArchitecture(string? pathOrFolderName)
    {
        if (string.IsNullOrWhiteSpace(pathOrFolderName))
        {
            return UnityArchitecture.Unknown;
        }

        var value = pathOrFolderName.ToLowerInvariant();
        if (value.Contains("arm64", StringComparison.Ordinal) ||
            value.Contains("aarch64", StringComparison.Ordinal))
        {
            return UnityArchitecture.Arm64;
        }

        if (value.Contains("win32", StringComparison.Ordinal) ||
            value.Contains("-x86", StringComparison.Ordinal) && !value.Contains("x86_64", StringComparison.Ordinal))
        {
            return UnityArchitecture.X86;
        }

        if (value.Contains("x86_64", StringComparison.Ordinal) ||
            value.Contains("-x64", StringComparison.Ordinal) ||
            value.Contains("x64", StringComparison.Ordinal))
        {
            return UnityArchitecture.X64;
        }

        // Modern Unity Windows editors default to 64-bit.
        return UnityArchitecture.X64;
    }

    public static string? TryExtractVersionFromPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var current = new DirectoryInfo(Path.GetFullPath(path));
        for (var depth = 0; depth < 6 && current is not null; depth++, current = current.Parent)
        {
            if (TryParse(current.Name, out var version))
            {
                return version;
            }
        }

        return null;
    }
}
