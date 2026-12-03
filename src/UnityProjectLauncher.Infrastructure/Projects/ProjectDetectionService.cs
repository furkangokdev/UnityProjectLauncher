using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Projects;

namespace UnityProjectLauncher.Infrastructure.Projects;

public sealed class ProjectDetectionService : IProjectDetectionService
{
    private readonly IFileSystem _fileSystem;
    private readonly IUnityInstallationService _unityInstallationService;
    private readonly ILogger<ProjectDetectionService> _logger;

    public ProjectDetectionService(
        IFileSystem fileSystem,
        IUnityInstallationService unityInstallationService,
        ILogger<ProjectDetectionService> logger)
    {
        _fileSystem = fileSystem;
        _unityInstallationService = unityInstallationService;
        _logger = logger;
    }

    public UnityProjectDetectionResult DetectUnityProject(string projectPath)
    {
        if (string.IsNullOrWhiteSpace(projectPath) || !_fileSystem.DirectoryExists(projectPath))
        {
            return new UnityProjectDetectionResult
            {
                IsUnityProject = false,
                Warning = "Project folder does not exist."
            };
        }

        var root = Path.GetFullPath(projectPath);
        var assets = Path.Combine(root, "Assets");
        var manifest = Path.Combine(root, "Packages", "manifest.json");
        var projectVersion = Path.Combine(root, "ProjectSettings", "ProjectVersion.txt");

        var hasAssets = _fileSystem.DirectoryExists(assets);
        var hasManifest = _fileSystem.FileExists(manifest);
        var hasVersionFile = _fileSystem.FileExists(projectVersion);

        string? version = null;
        if (hasVersionFile)
        {
            try
            {
                var contents = File.ReadAllText(projectVersion);
                version = UnityProjectVersionReader.TryReadVersion(contents);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogDebug(ex, "Unable to read ProjectVersion.txt at {Path}", projectVersion);
            }
        }

        var isUnity = hasAssets && (hasManifest || hasVersionFile);
        string? warning = null;
        if (!isUnity)
        {
            warning = "This repository does not look like a Unity project (missing Assets / Packages / ProjectSettings).";
        }
        else if (string.IsNullOrWhiteSpace(version))
        {
            warning = "Unity project detected, but the Editor version could not be read from ProjectVersion.txt.";
        }

        return new UnityProjectDetectionResult
        {
            IsUnityProject = isUnity,
            DetectedVersion = version,
            HasAssetsFolder = hasAssets,
            HasPackagesManifest = hasManifest,
            HasProjectVersionFile = hasVersionFile,
            ProjectRootPath = root,
            Warning = warning
        };
    }

    public async Task<string?> FindMatchingEditorPathAsync(
        string? requiredUnityVersion,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(requiredUnityVersion))
        {
            return null;
        }

        var editors = await _unityInstallationService.DetectInstalledEditorsAsync(cancellationToken)
            .ConfigureAwait(false);

        var exact = editors.FirstOrDefault(e =>
            string.Equals(e.Version, requiredUnityVersion, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact.EditorPath;
        }

        // Match major.minor.patch when revision suffix differs.
        var prefix = requiredUnityVersion.Split(' ')[0];
        var fuzzy = editors.FirstOrDefault(e =>
            e.Version.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            prefix.StartsWith(e.Version, StringComparison.OrdinalIgnoreCase));

        return fuzzy?.EditorPath;
    }
}
