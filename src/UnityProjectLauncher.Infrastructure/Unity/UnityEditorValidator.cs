using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Unity;

namespace UnityProjectLauncher.Infrastructure.Unity;

public sealed class UnityEditorValidator
{
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<UnityEditorValidator> _logger;

    public UnityEditorValidator(IFileSystem fileSystem, ILogger<UnityEditorValidator> logger)
    {
        _fileSystem = fileSystem;
        _logger = logger;
    }

    public Task<UnityEditorValidationResult> ValidateAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(path))
        {
            return Task.FromResult(UnityEditorValidationResult.Failure("Path is empty."));
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Task.FromResult(UnityEditorValidationResult.Failure("Path is invalid."));
        }

        var editorPath = ResolveExistingEditorExecutable(fullPath);
        if (editorPath is null)
        {
            if (!_fileSystem.FileExists(fullPath) && !_fileSystem.DirectoryExists(fullPath))
            {
                return Task.FromResult(UnityEditorValidationResult.Failure("Path does not exist."));
            }

            return Task.FromResult(
                UnityEditorValidationResult.Failure("Selected path is not a Unity Editor executable."));
        }

        if (!LooksLikeUnityExecutable(editorPath))
        {
            return Task.FromResult(
                UnityEditorValidationResult.Failure("File exists but does not appear to be Unity.exe."));
        }

        var installationPath = UnityPathRules.ResolveInstallationPath(editorPath);
        var version = UnityVersionParser.TryExtractVersionFromPath(installationPath)
                      ?? UnityVersionParser.TryExtractVersionFromPath(editorPath)
                      ?? "Unknown";

        if (UnityVersionParser.TryParse(version, out var parsedVersion))
        {
            version = parsedVersion;
        }

        var architecture = UnityVersionParser.ParseArchitecture(installationPath);

        return Task.FromResult(
            UnityEditorValidationResult.Success(version, editorPath, installationPath, architecture));
    }

    public UnityInstallation? TryCreateInstallation(
        string candidatePath,
        UnityDetectionSource source,
        string? knownVersion = null)
    {
        try
        {
            var editorPath = ResolveExistingEditorExecutable(candidatePath);
            var installationPath = editorPath is not null
                ? UnityPathRules.ResolveInstallationPath(editorPath)
                : ResolveInstallationCandidate(candidatePath);

            if (installationPath is null)
            {
                return null;
            }

            var version = knownVersion
                          ?? UnityVersionParser.TryExtractVersionFromPath(installationPath)
                          ?? "Unknown";

            if (UnityVersionParser.TryParse(version, out var parsed))
            {
                version = parsed;
            }

            var architecture = UnityVersionParser.ParseArchitecture(installationPath);
            var availability = DetermineAvailability(installationPath, editorPath);

            editorPath ??= Path.Combine(installationPath, "Editor", UnityPathRules.EditorExecutableName);

            return new UnityInstallation
            {
                Version = version,
                EditorPath = editorPath,
                InstallationPath = installationPath,
                Architecture = architecture,
                Availability = availability,
                DetectionSource = source
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _logger.LogDebug(ex, "Skipping inaccessible Unity candidate at {Path}", candidatePath);
            return null;
        }
    }

    private UnityAvailabilityStatus DetermineAvailability(string installationPath, string? editorPath)
    {
        if (editorPath is not null && _fileSystem.FileExists(editorPath) && LooksLikeUnityExecutable(editorPath))
        {
            return UnityAvailabilityStatus.Available;
        }

        if (_fileSystem.DirectoryExists(installationPath))
        {
            return UnityAvailabilityStatus.Incomplete;
        }

        return UnityAvailabilityStatus.Unavailable;
    }

    private string? ResolveExistingEditorExecutable(string path)
    {
        foreach (var candidate in UnityPathRules.GetCandidateExecutablePaths(path))
        {
            if (_fileSystem.FileExists(candidate) && UnityPathRules.IsUnityExecutableFileName(candidate))
            {
                return UnityPathRules.Normalize(candidate);
            }
        }

        return null;
    }

    private string? ResolveInstallationCandidate(string path)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);
            if (_fileSystem.DirectoryExists(fullPath))
            {
                var editorSubdir = Path.Combine(fullPath, "Editor");
                if (_fileSystem.DirectoryExists(editorSubdir) ||
                    _fileSystem.FileExists(Path.Combine(fullPath, UnityPathRules.EditorExecutableName)))
                {
                    return UnityPathRules.Normalize(fullPath);
                }

                if (UnityVersionParser.TryParse(Path.GetFileName(fullPath), out _))
                {
                    return UnityPathRules.Normalize(fullPath);
                }
            }

            if (_fileSystem.FileExists(fullPath))
            {
                return UnityPathRules.ResolveInstallationPath(fullPath);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }

        return null;
    }

    private bool LooksLikeUnityExecutable(string editorPath)
    {
        try
        {
            using var stream = _fileSystem.OpenRead(editorPath);
            if (stream.Length < 2)
            {
                return false;
            }

            Span<byte> header = stackalloc byte[2];
            var read = stream.Read(header);
            if (read < 2)
            {
                return false;
            }

            return header[0] == (byte)'M' && header[1] == (byte)'Z';
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _logger.LogDebug(ex, "Unable to inspect executable header for {Path}", editorPath);
            return UnityPathRules.IsUnityExecutableFileName(editorPath);
        }
    }
}
