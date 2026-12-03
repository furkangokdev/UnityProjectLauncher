using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Projects;

public static class DefaultFolderStructure
{
    public static IReadOnlyList<ProjectFolderOption> CreateDefault() =>
    [
        new() { RelativePath = "Assets/_Project/Art", DisplayName = "Art" },
        new() { RelativePath = "Assets/_Project/Audio", DisplayName = "Audio" },
        new() { RelativePath = "Assets/_Project/Materials", DisplayName = "Materials" },
        new() { RelativePath = "Assets/_Project/Prefabs", DisplayName = "Prefabs" },
        new() { RelativePath = "Assets/_Project/Scenes", DisplayName = "Scenes" },
        new() { RelativePath = "Assets/_Project/Scripts", DisplayName = "Scripts" },
        new() { RelativePath = "Assets/_Project/Settings", DisplayName = "Settings" },
        new() { RelativePath = "Assets/_Project/UI", DisplayName = "UI" },
        new() { RelativePath = "Assets/ThirdParty", DisplayName = "ThirdParty" }
    ];
}
