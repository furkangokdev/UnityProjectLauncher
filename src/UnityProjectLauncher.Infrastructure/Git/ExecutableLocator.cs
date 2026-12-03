namespace UnityProjectLauncher.Infrastructure.Git;

internal static class ExecutableLocator
{
    public static string? FindOnPath(params string[] names)
    {
        var extensions = OperatingSystem.IsWindows()
            ? new[] { string.Empty, ".exe", ".cmd", ".bat" }
            : new[] { string.Empty };

        foreach (var directory in EnumerateSearchDirectories())
        {
            foreach (var name in names)
            {
                foreach (var extension in extensions)
                {
                    var candidate = Path.Combine(directory, name + extension);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
        }

        return null;
    }

    private static IEnumerable<string> EnumerateSearchDirectories()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var directory in SplitPath(Environment.GetEnvironmentVariable("PATH")))
        {
            if (seen.Add(directory))
            {
                yield return directory;
            }
        }

        // Apps started before a tool was installed often keep a stale process PATH.
        // Also read the machine/user PATH from the environment store.
        if (OperatingSystem.IsWindows())
        {
            foreach (var directory in SplitPath(Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine)))
            {
                if (seen.Add(directory))
                {
                    yield return directory;
                }
            }

            foreach (var directory in SplitPath(Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User)))
            {
                if (seen.Add(directory))
                {
                    yield return directory;
                }
            }

            foreach (var directory in GetWindowsWellKnownDirectories())
            {
                if (seen.Add(directory))
                {
                    yield return directory;
                }
            }
        }
    }

    private static IEnumerable<string> GetWindowsWellKnownDirectories()
    {
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "GitHub CLI");

        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrWhiteSpace(programFilesX86))
        {
            yield return Path.Combine(programFilesX86, "GitHub CLI");
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            yield return Path.Combine(localAppData, "Programs", "GitHub CLI");
            yield return Path.Combine(localAppData, "Microsoft", "WinGet", "Links");
        }
    }

    private static IEnumerable<string> SplitPath(string? pathEnv)
    {
        if (string.IsNullOrWhiteSpace(pathEnv))
        {
            yield break;
        }

        foreach (var directory in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = directory.Trim().Trim('"');
            if (!string.IsNullOrWhiteSpace(trimmed))
            {
                yield return trimmed;
            }
        }
    }
}
