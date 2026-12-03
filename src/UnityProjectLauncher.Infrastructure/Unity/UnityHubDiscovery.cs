using System.Text.Json;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Unity;

public sealed class UnityHubDiscovery
{
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<UnityHubDiscovery> _logger;

    public UnityHubDiscovery(IFileSystem fileSystem, ILogger<UnityHubDiscovery> logger)
    {
        _fileSystem = fileSystem;
        _logger = logger;
    }

    public string? GetHubAppDataDirectory()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
        {
            return null;
        }

        return Path.Combine(appData, "UnityHub");
    }

    public bool IsHubConfigured()
    {
        var hubDir = GetHubAppDataDirectory();
        return hubDir is not null && _fileSystem.DirectoryExists(hubDir);
    }

    public async Task<IReadOnlyList<DiscoveredEditorCandidate>> DiscoverAsync(
        CancellationToken cancellationToken = default)
    {
        var results = new List<DiscoveredEditorCandidate>();
        var hubDir = GetHubAppDataDirectory();
        if (hubDir is null || !_fileSystem.DirectoryExists(hubDir))
        {
            _logger.LogInformation("Unity Hub configuration directory was not found.");
            return results;
        }

        foreach (var root in await ReadInstallRootsAsync(hubDir, cancellationToken).ConfigureAwait(false))
        {
            foreach (var versionDir in SafeEnumerateDirectories(root))
            {
                results.Add(new DiscoveredEditorCandidate(
                    versionDir,
                    Path.GetFileName(versionDir),
                    UnityDetectionSource.UnityHub));
            }
        }

        var metadataCandidates = await ReadEditorsMetadataAsync(hubDir, cancellationToken)
            .ConfigureAwait(false);
        results.AddRange(metadataCandidates);

        return results;
    }

    private async Task<IReadOnlyList<string>> ReadInstallRootsAsync(
        string hubDir,
        CancellationToken cancellationToken)
    {
        var roots = new List<string>
        {
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Unity",
                "Hub",
                "Editor")
        };

        var secondaryPathFile = Path.Combine(hubDir, "secondaryInstallPath.json");
        if (_fileSystem.FileExists(secondaryPathFile))
        {
            try
            {
                var content = await _fileSystem
                    .ReadAllTextAsync(secondaryPathFile, cancellationToken)
                    .ConfigureAwait(false);

                foreach (var path in ParseSecondaryInstallPaths(content))
                {
                    if (!roots.Any(existing =>
                            string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)))
                    {
                        roots.Add(path);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                _logger.LogWarning(ex, "Failed to read Unity Hub secondary install path.");
            }
        }

        return roots
            .Where(root => !string.IsNullOrWhiteSpace(root))
            .Select(root =>
            {
                try
                {
                    return Path.GetFullPath(root);
                }
                catch
                {
                    return null;
                }
            })
            .Where(root => root is not null)
            .Cast<string>()
            .ToArray();
    }

    public static IEnumerable<string> ParseSecondaryInstallPaths(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            yield break;
        }

        using var document = JsonDocument.Parse(content);
        var root = document.RootElement;

        if (root.ValueKind == JsonValueKind.String)
        {
            var value = root.GetString();
            if (!string.IsNullOrWhiteSpace(value))
            {
                yield return value;
            }

            yield break;
        }

        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var value = item.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        yield return value;
                    }
                }
            }
        }
    }

    private async Task<IReadOnlyList<DiscoveredEditorCandidate>> ReadEditorsMetadataAsync(
        string hubDir,
        CancellationToken cancellationToken)
    {
        var candidates = new List<DiscoveredEditorCandidate>();
        foreach (var fileName in new[] { "editors-v2.json", "editors.json" })
        {
            var path = Path.Combine(hubDir, fileName);
            if (!_fileSystem.FileExists(path))
            {
                continue;
            }

            try
            {
                var content = await _fileSystem.ReadAllTextAsync(path, cancellationToken)
                    .ConfigureAwait(false);
                candidates.AddRange(ParseEditorsMetadata(content));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                _logger.LogWarning(ex, "Failed to parse Unity Hub editors metadata at {Path}", path);
            }
        }

        return candidates;
    }

    public static IReadOnlyList<DiscoveredEditorCandidate> ParseEditorsMetadata(string content)
    {
        var results = new List<DiscoveredEditorCandidate>();
        using var document = JsonDocument.Parse(content);
        var root = document.RootElement;

        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("data", out var data) &&
            data.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in data.EnumerateArray())
            {
                AddFromMetadataItem(item, results);
            }

            return results;
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in root.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.Object)
                {
                    AddFromMetadataItem(property.Value, results, property.Name);
                }
            }
        }

        return results;
    }

    private static void AddFromMetadataItem(
        JsonElement item,
        ICollection<DiscoveredEditorCandidate> results,
        string? fallbackVersion = null)
    {
        var version = fallbackVersion;
        if (item.TryGetProperty("version", out var versionElement) &&
            versionElement.ValueKind == JsonValueKind.String)
        {
            version = versionElement.GetString() ?? fallbackVersion;
        }

        foreach (var location in EnumerateLocations(item))
        {
            results.Add(new DiscoveredEditorCandidate(
                location,
                version,
                UnityDetectionSource.UnityHubMetadata));
        }
    }

    private static IEnumerable<string> EnumerateLocations(JsonElement item)
    {
        if (!item.TryGetProperty("location", out var locationElement))
        {
            yield break;
        }

        if (locationElement.ValueKind == JsonValueKind.String)
        {
            var value = locationElement.GetString();
            if (!string.IsNullOrWhiteSpace(value))
            {
                yield return value;
            }

            yield break;
        }

        if (locationElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in locationElement.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String)
                {
                    var value = entry.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        yield return value;
                    }
                }
            }
        }
    }

    private IEnumerable<string> SafeEnumerateDirectories(string root)
    {
        if (!_fileSystem.DirectoryExists(root))
        {
            yield break;
        }

        foreach (var directory in _fileSystem.EnumerateDirectories(root))
        {
            yield return directory;
        }
    }
}

public sealed record DiscoveredEditorCandidate(
    string Path,
    string? Version,
    UnityDetectionSource Source);
