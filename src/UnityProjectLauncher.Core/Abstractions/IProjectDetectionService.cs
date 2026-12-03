using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IProjectDetectionService
{
    UnityProjectDetectionResult DetectUnityProject(string projectPath);

    Task<string?> FindMatchingEditorPathAsync(
        string? requiredUnityVersion,
        CancellationToken cancellationToken = default);
}
