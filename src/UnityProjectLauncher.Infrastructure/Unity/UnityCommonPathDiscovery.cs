using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Unity;

public sealed class UnityCommonPathDiscovery
{
    private readonly IFileSystem _fileSystem;

    public UnityCommonPathDiscovery(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public IReadOnlyList<DiscoveredEditorCandidate> Discover()
    {
        var results = new List<DiscoveredEditorCandidate>();

        foreach (var root in GetCommonRoots())
        {
            if (!_fileSystem.DirectoryExists(root))
            {
                continue;
            }

            // Root may already be an Editor folder containing version directories.
            foreach (var directory in _fileSystem.EnumerateDirectories(root))
            {
                results.Add(new DiscoveredEditorCandidate(
                    directory,
                    Path.GetFileName(directory),
                    UnityDetectionSource.CommonPath));
            }

            // Or a single non-Hub install: C:\Program Files\Unity\Editor\Unity.exe
            var directEditor = Path.Combine(root, "Editor", "Unity.exe");
            if (_fileSystem.FileExists(directEditor))
            {
                results.Add(new DiscoveredEditorCandidate(
                    root,
                    Path.GetFileName(root),
                    UnityDetectionSource.CommonPath));
            }
        }

        return results;
    }

    private static IEnumerable<string> GetCommonRoots()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        yield return Path.Combine(programFiles, "Unity", "Hub", "Editor");
        yield return Path.Combine(programFiles, "Unity");
        yield return Path.Combine(programFilesX86, "Unity", "Hub", "Editor");
        yield return Path.Combine(programFilesX86, "Unity");
        yield return Path.Combine(localAppData, "Unity", "Hub", "Editor");
        yield return @"C:\Unity";
        yield return @"C:\UnityEditors";
        yield return @"D:\Unity";
        yield return @"D:\Unity\Hub\Editor";
        yield return @"D:\Program Files\Unity\Hub\Editor";
    }
}
