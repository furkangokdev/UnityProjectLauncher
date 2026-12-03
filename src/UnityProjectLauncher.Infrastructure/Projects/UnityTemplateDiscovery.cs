using System.Formats.Tar;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Unity;

namespace UnityProjectLauncher.Infrastructure.Projects;

public sealed partial class UnityTemplateDiscovery
{
    [GeneratedRegex(@"^(?<id>com\.unity\.template\.[a-z0-9\.\-]+)-(?<version>\d+\.\d+\.\d+)\.tgz$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TemplateFileRegex();

    private readonly IFileSystem _fileSystem;
    private readonly ILogger<UnityTemplateDiscovery> _logger;

    public UnityTemplateDiscovery(IFileSystem fileSystem, ILogger<UnityTemplateDiscovery> logger)
    {
        _fileSystem = fileSystem;
        _logger = logger;
    }

    public async Task<IReadOnlyList<UnityProjectTemplate>> DiscoverAsync(
        string unityEditorPath,
        CancellationToken cancellationToken = default)
    {
        var templates = new Dictionary<string, UnityProjectTemplate>(StringComparer.OrdinalIgnoreCase);

        foreach (var directory in GetTemplateDirectories(unityEditorPath))
        {
            if (!_fileSystem.DirectoryExists(directory))
            {
                continue;
            }

            foreach (var file in EnumerateTemplatePackages(directory))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var template = await CreateFromPackageAsync(file, cancellationToken).ConfigureAwait(false);
                if (template is null)
                {
                    continue;
                }

                // Prefer editor-local packages over Hub cache duplicates.
                if (!templates.ContainsKey(template.Id) ||
                    directory.Contains("PackageManager", StringComparison.OrdinalIgnoreCase))
                {
                    templates[template.Id] = template;
                }
            }
        }

        if (templates.Count == 0)
        {
            _logger.LogWarning(
                "No Unity project templates found for editor {Editor}. Using fallback templates.",
                unityEditorPath);
            return CreateFallbackTemplates();
        }

        return templates.Values
            .OrderBy(t => GetSortRank(t.Id))
            .ThenBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IEnumerable<string> GetTemplateDirectories(string unityEditorPath)
    {
        var installationPath = UnityPathRules.ResolveInstallationPath(unityEditorPath);
        yield return Path.Combine(
            installationPath,
            "Editor",
            "Data",
            "Resources",
            "PackageManager",
            "ProjectTemplates");

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (!string.IsNullOrWhiteSpace(appData))
        {
            yield return Path.Combine(appData, "UnityHub", "Templates");
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            yield return Path.Combine(localAppData, "Unity", "cache", "packages", "packages.unity.com");
        }
    }

    private IEnumerable<string> EnumerateTemplatePackages(string directory)
    {
        try
        {
            return Directory.EnumerateFiles(directory, "com.unity.template.*.tgz", SearchOption.TopDirectoryOnly);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogDebug(ex, "Unable to enumerate templates in {Directory}", directory);
            return [];
        }
    }

    private async Task<UnityProjectTemplate?> CreateFromPackageAsync(
        string packagePath,
        CancellationToken cancellationToken)
    {
        var fileName = Path.GetFileName(packagePath);
        var match = TemplateFileRegex().Match(fileName);
        if (!match.Success)
        {
            return null;
        }

        var id = match.Groups["id"].Value;
        var metadata = await TryReadPackageMetadataAsync(packagePath, cancellationToken).ConfigureAwait(false);

        return new UnityProjectTemplate
        {
            Id = id,
            DisplayName = metadata?.DisplayName ?? FormatDisplayName(id),
            Description = metadata?.Description ?? BuildDescription(id),
            PackagePath = packagePath,
            IsFallback = false,
            UsesDefaultEmptyProject = false
        };
    }

    private async Task<PackageMetadata?> TryReadPackageMetadataAsync(
        string packagePath,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var fileStream = File.OpenRead(packagePath);
            await using var gzip = new GZipStream(fileStream, CompressionMode.Decompress);
            await using var tar = new TarReader(gzip);

            TarEntry? entry;
            while ((entry = await tar.GetNextEntryAsync(copyData: true, cancellationToken).ConfigureAwait(false)) is not null)
            {
                if (entry.EntryType is not TarEntryType.RegularFile &&
                    entry.EntryType is not TarEntryType.V7RegularFile)
                {
                    continue;
                }

                if (!entry.Name.EndsWith("package.json", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (entry.DataStream is null)
                {
                    return null;
                }

                using var reader = new StreamReader(entry.DataStream);
                var json = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;

                var displayName = root.TryGetProperty("displayName", out var display)
                    ? display.GetString()
                    : null;
                var description = root.TryGetProperty("description", out var desc)
                    ? desc.GetString()
                    : null;

                return new PackageMetadata(displayName, description);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            _logger.LogDebug(ex, "Unable to read package metadata from {Package}", packagePath);
        }

        return null;
    }

    private static IReadOnlyList<UnityProjectTemplate> CreateFallbackTemplates() =>
    [
        new()
        {
            Id = "fallback.3d",
            DisplayName = "3D (Built-in)",
            Description = "Creates an empty Unity project using the Editor default (-createProject).",
            IsFallback = true,
            UsesDefaultEmptyProject = true
        },
        new()
        {
            Id = "fallback.2d",
            DisplayName = "2D (Fallback)",
            Description = "Template package not found. Falls back to an empty Unity project.",
            IsFallback = true,
            UsesDefaultEmptyProject = true
        }
    ];

    private static string FormatDisplayName(string id)
    {
        var leaf = id.Replace("com.unity.template.", string.Empty, StringComparison.OrdinalIgnoreCase);
        return leaf switch
        {
            "2d" => "2D",
            "3d" => "3D",
            "universal-2d" => "Universal 2D (URP)",
            "universal" => "Universal 3D (URP)",
            "urp-blank" => "URP Blank",
            "3d-cross-platform" => "Universal 3D (URP)",
            "2d-cross-platform" => "Universal 2D (URP)",
            "3d-high-end" => "High Definition 3D (HDRP)",
            "hdrp" => "High Definition 3D (HDRP)",
            _ => Prettify(leaf)
        };
    }

    private static string BuildDescription(string id)
    {
        var leaf = id.Replace("com.unity.template.", string.Empty, StringComparison.OrdinalIgnoreCase);
        return leaf switch
        {
            "2d" => "Built-in render pipeline configured for 2D projects.",
            "3d" => "Built-in render pipeline 3D starter project.",
            "universal" or "3d-cross-platform" or "urp-blank" =>
                "Universal Render Pipeline (URP) 3D project template.",
            "universal-2d" or "2d-cross-platform" =>
                "Universal Render Pipeline (URP) 2D project template.",
            "3d-high-end" or "hdrp" =>
                "High Definition Render Pipeline (HDRP) project template.",
            _ => $"Unity project template package '{id}'."
        };
    }

    private static string Prettify(string leaf) =>
        string.Join(' ', leaf.Split(['-', '.'], StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

    private static int GetSortRank(string id)
    {
        var leaf = id.Replace("com.unity.template.", string.Empty, StringComparison.OrdinalIgnoreCase);
        return leaf switch
        {
            "2d" or "2d-cross-platform" => 0,
            "3d" => 1,
            "universal" or "3d-cross-platform" or "urp-blank" => 2,
            "universal-2d" => 3,
            "3d-high-end" or "hdrp" => 4,
            _ when id.StartsWith("fallback", StringComparison.OrdinalIgnoreCase) => 100,
            _ => 50
        };
    }

    private sealed record PackageMetadata(string? DisplayName, string? Description);
}
