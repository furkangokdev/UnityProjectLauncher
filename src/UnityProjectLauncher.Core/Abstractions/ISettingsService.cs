using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface ISettingsService
{
    AppSettings Settings { get; }

    Task LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(CancellationToken cancellationToken = default);
}
