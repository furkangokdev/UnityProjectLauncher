using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IUnityInstallationService
{
    Task<IReadOnlyList<UnityInstallation>> DetectInstalledEditorsAsync(
        CancellationToken cancellationToken = default);

    Task<UnityEditorValidationResult> ValidateEditorAsync(
        string path,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetEditorVersionsAsync(
        CancellationToken cancellationToken = default);

    Task<UnityInstallation> AddManualInstallationAsync(
        string path,
        CancellationToken cancellationToken = default);
}
