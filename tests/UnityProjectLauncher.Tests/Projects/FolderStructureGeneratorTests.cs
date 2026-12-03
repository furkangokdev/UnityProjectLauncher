using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Projects;
using UnityProjectLauncher.Infrastructure.Projects;

namespace UnityProjectLauncher.Tests.Projects;

public sealed class FolderStructureGeneratorTests
{
    [Fact]
    public async Task CreateFoldersAsync_CreatesEnabledFoldersOnly()
    {
        var root = Path.Combine(Path.GetTempPath(), $"upl-folders-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var folders = DefaultFolderStructure.CreateDefault().ToList();
            folders[0].IsEnabled = false;

            var generator = new FolderStructureGenerator(NullLogger<FolderStructureGenerator>.Instance);
            await generator.CreateFoldersAsync(root, folders);

            Directory.Exists(Path.Combine(root, "Assets", "_Project", "Art")).Should().BeFalse();
            Directory.Exists(Path.Combine(root, "Assets", "_Project", "Scripts")).Should().BeTrue();
            Directory.Exists(Path.Combine(root, "Assets", "ThirdParty")).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task CreateOptionalFilesAsync_WritesRequestedFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), $"upl-opts-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(root, "Assets", "_Project", "Scripts"));

        try
        {
            var configuration = new NewProjectConfiguration
            {
                ProjectName = "Demo",
                ProjectNamespace = "Demo",
                UnityVersion = "2022.3.10f1",
                Folders = DefaultFolderStructure.CreateDefault().ToList(),
                CreateAssemblyDefinition = true,
                CreateReadme = true,
                CreateEditorConfig = true,
                Template = new UnityProjectTemplate
                {
                    Id = "fallback.3d",
                    DisplayName = "3D",
                    UsesDefaultEmptyProject = true
                }
            };

            var generator = new FolderStructureGenerator(NullLogger<FolderStructureGenerator>.Instance);
            await generator.CreateOptionalFilesAsync(root, configuration);

            File.Exists(Path.Combine(root, "README.md")).Should().BeTrue();
            File.Exists(Path.Combine(root, ".editorconfig")).Should().BeTrue();
            Directory.EnumerateFiles(Path.Combine(root, "Assets", "_Project", "Scripts"), "*.asmdef")
                .Should().NotBeEmpty();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
