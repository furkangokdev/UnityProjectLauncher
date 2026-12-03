namespace UnityProjectLauncher.Core.Abstractions;

public interface IRepositoryCloneService
{
    Task CloneAsync(
        string repositoryUrl,
        string destinationPath,
        IProgress<string>? outputProgress = null,
        CancellationToken cancellationToken = default);
}
