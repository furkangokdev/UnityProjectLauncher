namespace UnityProjectLauncher.Core.Models;

public sealed class NewProjectConfiguration
{
    public string ProjectName { get; set; } = string.Empty;

    public string CompanyName { get; set; } = string.Empty;

    public string ProjectNamespace { get; set; } = string.Empty;

    public string ProjectLocation { get; set; } = string.Empty;

    public string UnityEditorPath { get; set; } = string.Empty;

    public string UnityVersion { get; set; } = string.Empty;

    public UnityProjectTemplate? Template { get; set; }

    public List<ProjectFolderOption> Folders { get; set; } = [];

    public bool CreateAssemblyDefinition { get; set; } = true;

    public bool CreateReadme { get; set; } = true;

    public bool CreateEditorConfig { get; set; } = true;

    public GitSetupOptions Git { get; set; } = new();

    public string ProjectPath =>
        string.IsNullOrWhiteSpace(ProjectLocation) || string.IsNullOrWhiteSpace(ProjectName)
            ? string.Empty
            : Path.Combine(ProjectLocation, ProjectName);
}
