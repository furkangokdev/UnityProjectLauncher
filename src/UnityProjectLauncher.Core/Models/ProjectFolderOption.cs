namespace UnityProjectLauncher.Core.Models;

public sealed class ProjectFolderOption
{
    public required string RelativePath { get; init; }

    public required string DisplayName { get; init; }

    public bool IsEnabled { get; set; } = true;

    public bool IsCustom { get; init; }
}
