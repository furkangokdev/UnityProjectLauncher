namespace UnityProjectLauncher.Core.Models;

public sealed class UnityProjectDetectionResult
{
    public bool IsUnityProject { get; init; }

    public string? DetectedVersion { get; init; }

    public bool HasAssetsFolder { get; init; }

    public bool HasPackagesManifest { get; init; }

    public bool HasProjectVersionFile { get; init; }

    public string? ProjectRootPath { get; init; }

    public string? Warning { get; init; }
}
