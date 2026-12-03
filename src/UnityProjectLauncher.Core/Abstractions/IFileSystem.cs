namespace UnityProjectLauncher.Core.Abstractions;

public interface IFileSystem
{
    bool FileExists(string path);

    bool DirectoryExists(string path);

    IEnumerable<string> EnumerateDirectories(string path);

    Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken = default);

    Stream OpenRead(string path);
}
