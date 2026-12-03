namespace UnityProjectLauncher.Core.Models;

public sealed class UnityInstallation
{
    public required string Version { get; init; }

    public required string EditorPath { get; init; }

    public required string InstallationPath { get; init; }

    public UnityArchitecture Architecture { get; init; } = UnityArchitecture.Unknown;

    public UnityAvailabilityStatus Availability { get; init; } = UnityAvailabilityStatus.Unavailable;

    public UnityDetectionSource DetectionSource { get; init; }

    public string NormalizedEditorPath => NormalizePath(EditorPath);

    public static string NormalizePath(string path) =>
        Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
