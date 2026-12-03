namespace UnityProjectLauncher.Core.Projects;

public static class ProjectPaths
{
    /// <summary>
    /// Default parent folder for GitHub-first workflows: Documents\GitHub.
    /// </summary>
    public static string GetDefaultGitHubProjectsFolder(bool ensureExists = true)
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "GitHub");

        if (ensureExists)
        {
            Directory.CreateDirectory(path);
        }

        return path;
    }

    public static string ResolveGitHubProjectsFolder(string? preferred)
    {
        if (!string.IsNullOrWhiteSpace(preferred))
        {
            var trimmed = preferred.Trim();
            try
            {
                Directory.CreateDirectory(trimmed);
                return Path.GetFullPath(trimmed);
            }
            catch
            {
                // Fall through to default when the preferred path cannot be created.
            }
        }

        return GetDefaultGitHubProjectsFolder();
    }
}
