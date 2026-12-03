using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IUnityProjectService
{
    Task<IReadOnlyList<UnityProjectTemplate>> GetAvailableTemplatesAsync(
        string unityEditorPath,
        CancellationToken cancellationToken = default);

    Task<ConfigurationValidationResult> ValidateProjectConfigurationAsync(
        NewProjectConfiguration configuration,
        CancellationToken cancellationToken = default);

    Task<ProjectCreationResult> CreateProjectAsync(
        NewProjectConfiguration configuration,
        IProgress<ProjectCreationProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
