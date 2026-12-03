namespace UnityProjectLauncher.Core.Models;

public sealed class UnityProjectTemplate
{
    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    public string Description { get; init; } = string.Empty;

    public string? PackagePath { get; init; }

    public bool IsFallback { get; init; }

    /// <summary>
    /// When true, project creation uses -createProject without -cloneFromTemplate.
    /// </summary>
    public bool UsesDefaultEmptyProject { get; init; }
}
