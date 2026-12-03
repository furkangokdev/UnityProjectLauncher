namespace UnityProjectLauncher.Core.Projects;

public static class ProjectPathValidator
{
    public static bool IsValidLocation(string? location, out string? error)
    {
        if (string.IsNullOrWhiteSpace(location))
        {
            error = "Project location is required.";
            return false;
        }

        try
        {
            var full = Path.GetFullPath(location);
            if (full.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                error = "Project location contains invalid characters.";
                return false;
            }

            var root = Path.GetPathRoot(full);
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                error = "Project location drive is not available.";
                return false;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = "Project location is not a valid path.";
            return false;
        }

        error = null;
        return true;
    }

    public static bool CanCreateProjectAt(string projectPath, out string? error)
    {
        if (string.IsNullOrWhiteSpace(projectPath))
        {
            error = "Project path is empty.";
            return false;
        }

        try
        {
            var full = Path.GetFullPath(projectPath);
            if (File.Exists(full))
            {
                error = "A file already exists at the project path.";
                return false;
            }

            if (Directory.Exists(full))
            {
                if (Directory.EnumerateFileSystemEntries(full).Any())
                {
                    error = "Destination folder already exists and is not empty.";
                    return false;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            error = "Unable to access the destination path.";
            return false;
        }

        error = null;
        return true;
    }
}
