using System.Diagnostics;
using System.IO;
using Microsoft.Extensions.Logging;

namespace UnityProjectLauncher.App.Services;

public sealed class ExternalApplicationService : IExternalApplicationService
{
    private readonly ILogger<ExternalApplicationService> _logger;
    private readonly string? _riderPath;
    private readonly string? _cursorPath;

    public ExternalApplicationService(ILogger<ExternalApplicationService> logger)
    {
        _logger = logger;
        _riderPath = FindRider();
        _cursorPath = FindCursor();
    }

    public bool CanOpenFolder => true;

    public bool CanOpenWithUnity => true;

    public bool CanOpenWithRider => !string.IsNullOrWhiteSpace(_riderPath);

    public bool CanOpenWithCursor => !string.IsNullOrWhiteSpace(_cursorPath);

    public void OpenFolder(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path))
        {
            throw new DirectoryNotFoundException(path);
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{path}\"",
            UseShellExecute = true
        });
    }

    public void OpenWithUnity(string unityEditorPath, string projectPath)
    {
        if (!File.Exists(unityEditorPath))
        {
            throw new FileNotFoundException("Unity Editor not found.", unityEditorPath);
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = unityEditorPath,
            ArgumentList = { "-projectPath", projectPath },
            UseShellExecute = false
        });
    }

    public void OpenWithRider(string projectPath)
    {
        if (string.IsNullOrWhiteSpace(_riderPath))
        {
            throw new InvalidOperationException("JetBrains Rider was not found.");
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = _riderPath,
            ArgumentList = { projectPath },
            UseShellExecute = false
        });
    }

    public void OpenWithCursor(string projectPath)
    {
        if (string.IsNullOrWhiteSpace(_cursorPath))
        {
            throw new InvalidOperationException("Cursor was not found.");
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = _cursorPath,
            ArgumentList = { projectPath },
            UseShellExecute = false
        });
    }

    public void OpenUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new ArgumentException("URL is empty.", nameof(url));
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = url,
            UseShellExecute = true
        });
    }

    private string? FindRider()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(local))
        {
            var toolbox = Path.Combine(local, "JetBrains", "Toolbox", "apps", "Rider");
            if (Directory.Exists(toolbox))
            {
                candidates.AddRange(Directory.EnumerateFiles(toolbox, "rider64.exe", SearchOption.AllDirectories));
            }
        }

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var jetbrains = Path.Combine(programFiles, "JetBrains");
        if (Directory.Exists(jetbrains))
        {
            candidates.AddRange(Directory.EnumerateFiles(jetbrains, "rider64.exe", SearchOption.AllDirectories));
        }

        var fromPath = FindOnPath("rider.bat", "rider64.exe", "rider");
        if (fromPath is not null)
        {
            candidates.Add(fromPath);
        }

        var selected = candidates
            .Where(File.Exists)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();

        if (selected is not null)
        {
            _logger.LogInformation("Detected Rider at {Path}", selected);
        }

        return selected;
    }

    private string? FindCursor()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(local))
        {
            candidates.Add(Path.Combine(local, "Programs", "cursor", "Cursor.exe"));
            candidates.Add(Path.Combine(local, "cursor", "Cursor.exe"));
        }

        var fromPath = FindOnPath("cursor.cmd", "cursor.exe", "cursor");
        if (fromPath is not null)
        {
            candidates.Add(fromPath);
        }

        var selected = candidates.FirstOrDefault(File.Exists);
        if (selected is not null)
        {
            _logger.LogInformation("Detected Cursor at {Path}", selected);
        }

        return selected;
    }

    private static string? FindOnPath(params string[] names)
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv))
        {
            return null;
        }

        foreach (var directory in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var name in names)
            {
                var candidate = Path.Combine(directory.Trim('"'), name);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }
}
