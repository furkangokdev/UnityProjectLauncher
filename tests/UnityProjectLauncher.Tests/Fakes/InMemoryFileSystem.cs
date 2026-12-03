using System.Text;
using UnityProjectLauncher.Core.Abstractions;

namespace UnityProjectLauncher.Tests.Fakes;

public sealed class InMemoryFileSystem : IFileSystem
{
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _directories = new(StringComparer.OrdinalIgnoreCase);

    public void AddDirectory(string path)
    {
        _directories.Add(Normalize(path));
        EnsureParents(path);
    }

    public void AddFile(string path, string contents = "MZ")
    {
        var normalized = Normalize(path);
        EnsureParents(normalized);
        _files[normalized] = Encoding.ASCII.GetBytes(contents);
        _directories.Add(Path.GetDirectoryName(normalized)!);
    }

    public bool FileExists(string path) => _files.ContainsKey(Normalize(path));

    public bool DirectoryExists(string path) => _directories.Contains(Normalize(path));

    public IEnumerable<string> EnumerateDirectories(string path)
    {
        var root = Normalize(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return _directories
            .Where(dir =>
            {
                var parent = Path.GetDirectoryName(dir);
                return parent is not null &&
                       string.Equals(Normalize(parent), root, StringComparison.OrdinalIgnoreCase);
            })
            .OrderBy(dir => dir, StringComparer.OrdinalIgnoreCase);
    }

    public Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken = default)
    {
        if (!_files.TryGetValue(Normalize(path), out var bytes))
        {
            throw new FileNotFoundException(path);
        }

        return Task.FromResult(Encoding.UTF8.GetString(bytes));
    }

    public Stream OpenRead(string path)
    {
        if (!_files.TryGetValue(Normalize(path), out var bytes))
        {
            throw new FileNotFoundException(path);
        }

        return new MemoryStream(bytes, writable: false);
    }

    private void EnsureParents(string path)
    {
        var current = Path.GetDirectoryName(Normalize(path));
        while (!string.IsNullOrWhiteSpace(current))
        {
            _directories.Add(Normalize(current));
            current = Path.GetDirectoryName(current);
        }
    }

    private static string Normalize(string path) =>
        Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
