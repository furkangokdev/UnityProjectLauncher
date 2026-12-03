using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Core.Abstractions;

public interface IProjectHistoryService
{
    IReadOnlyList<ProjectHistoryEntry> Entries { get; }

    Task LoadAsync(CancellationToken cancellationToken = default);

    Task AddAsync(ProjectHistoryEntry entry, CancellationToken cancellationToken = default);

    Task UpdateAsync(ProjectHistoryEntry entry, CancellationToken cancellationToken = default);

    Task SaveAsync(CancellationToken cancellationToken = default);
}
