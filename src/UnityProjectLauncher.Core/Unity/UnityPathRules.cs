namespace UnityProjectLauncher.Core.Unity;

public static class UnityPathRules
{
    public const string EditorExecutableName = "Unity.exe";

    public static bool IsUnityExecutableFileName(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        string.Equals(Path.GetFileName(path), EditorExecutableName, StringComparison.OrdinalIgnoreCase);

    public static string GetCandidateExecutableFromDirectory(string directoryPath)
    {
        var fullPath = Path.GetFullPath(directoryPath);
        var direct = Path.Combine(fullPath, EditorExecutableName);
        var nested = Path.Combine(fullPath, "Editor", EditorExecutableName);
        return nested;
    }

    public static IEnumerable<string> GetCandidateExecutablePaths(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            yield break;
        }

        var fullPath = Path.GetFullPath(path);

        if (IsUnityExecutableFileName(fullPath))
        {
            yield return fullPath;
            yield break;
        }

        yield return Path.Combine(fullPath, EditorExecutableName);
        yield return Path.Combine(fullPath, "Editor", EditorExecutableName);
    }

    public static string ResolveInstallationPath(string editorExecutablePath)
    {
        var editorDirectory = Path.GetDirectoryName(Path.GetFullPath(editorExecutablePath));
        if (string.IsNullOrWhiteSpace(editorDirectory))
        {
            return Path.GetFullPath(editorExecutablePath);
        }

        var directoryName = Path.GetFileName(editorDirectory);
        if (string.Equals(directoryName, "Editor", StringComparison.OrdinalIgnoreCase))
        {
            return Path.GetDirectoryName(editorDirectory) ?? editorDirectory;
        }

        return editorDirectory;
    }

    public static bool PathsEqual(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
        {
            return false;
        }

        try
        {
            return string.Equals(
                Normalize(left),
                Normalize(right),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    public static string Normalize(string path) =>
        Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
