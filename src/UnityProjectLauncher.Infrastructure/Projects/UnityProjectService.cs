using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Projects;
using UnityProjectLauncher.Core.Unity;

namespace UnityProjectLauncher.Infrastructure.Projects;

public sealed class UnityProjectService : IUnityProjectService
{
    private static readonly TimeSpan CreateProjectTimeout = TimeSpan.FromMinutes(20);

    private readonly UnityTemplateDiscovery _templateDiscovery;
    private readonly IProcessRunner _processRunner;
    private readonly FolderStructureGenerator _folderStructureGenerator;
    private readonly IProjectHistoryService _projectHistoryService;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<UnityProjectService> _logger;

    public UnityProjectService(
        UnityTemplateDiscovery templateDiscovery,
        IProcessRunner processRunner,
        FolderStructureGenerator folderStructureGenerator,
        IProjectHistoryService projectHistoryService,
        IFileSystem fileSystem,
        ILogger<UnityProjectService> logger)
    {
        _templateDiscovery = templateDiscovery;
        _processRunner = processRunner;
        _folderStructureGenerator = folderStructureGenerator;
        _projectHistoryService = projectHistoryService;
        _fileSystem = fileSystem;
        _logger = logger;
    }

    public Task<IReadOnlyList<UnityProjectTemplate>> GetAvailableTemplatesAsync(
        string unityEditorPath,
        CancellationToken cancellationToken = default) =>
        _templateDiscovery.DiscoverAsync(unityEditorPath, cancellationToken);

    public Task<ConfigurationValidationResult> ValidateProjectConfigurationAsync(
        NewProjectConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var issues = new List<ValidationIssue>();

        if (!ProjectNameValidator.IsValid(configuration.ProjectName, out var nameError))
        {
            issues.Add(new ValidationIssue { FieldName = nameof(configuration.ProjectName), Message = nameError! });
        }

        if (!NamespaceGenerator.IsValid(configuration.ProjectNamespace, out var nsError))
        {
            issues.Add(new ValidationIssue { FieldName = nameof(configuration.ProjectNamespace), Message = nsError! });
        }

        if (!ProjectPathValidator.IsValidLocation(configuration.ProjectLocation, out var locationError))
        {
            issues.Add(new ValidationIssue { FieldName = nameof(configuration.ProjectLocation), Message = locationError! });
        }

        if (!ProjectPathValidator.CanCreateProjectAt(configuration.ProjectPath, out var projectPathError))
        {
            issues.Add(new ValidationIssue { FieldName = "ProjectPath", Message = projectPathError! });
        }

        if (string.IsNullOrWhiteSpace(configuration.UnityEditorPath) ||
            !_fileSystem.FileExists(configuration.UnityEditorPath) ||
            !UnityPathRules.IsUnityExecutableFileName(configuration.UnityEditorPath))
        {
            issues.Add(new ValidationIssue
            {
                FieldName = nameof(configuration.UnityEditorPath),
                Message = "A valid Unity Editor executable is required."
            });
        }

        if (configuration.Template is null)
        {
            issues.Add(new ValidationIssue
            {
                FieldName = nameof(configuration.Template),
                Message = "A project template is required."
            });
        }
        else if (!configuration.Template.UsesDefaultEmptyProject &&
                 (string.IsNullOrWhiteSpace(configuration.Template.PackagePath) ||
                  !_fileSystem.FileExists(configuration.Template.PackagePath)))
        {
            issues.Add(new ValidationIssue
            {
                FieldName = nameof(configuration.Template),
                Message = "The selected template package is missing."
            });
        }

        return Task.FromResult(new ConfigurationValidationResult { Issues = issues });
    }

    public async Task<ProjectCreationResult> CreateProjectAsync(
        NewProjectConfiguration configuration,
        IProgress<ProjectCreationProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        Report(progress, ProjectCreationStage.ValidatingConfiguration, "Validating configuration…");

        var validation = await ValidateProjectConfigurationAsync(configuration, cancellationToken)
            .ConfigureAwait(false);
        if (!validation.IsValid)
        {
            var message = string.Join(Environment.NewLine, validation.Issues.Select(i => i.Message));
            Report(progress, ProjectCreationStage.Failed, message);
            return ProjectCreationResult.Failure(message, ProjectCreationStage.ValidatingConfiguration);
        }

        var projectPath = Path.GetFullPath(configuration.ProjectPath);

        try
        {
            Directory.CreateDirectory(configuration.ProjectLocation);

            Report(progress, ProjectCreationStage.CreatingUnityProject, "Creating Unity project…");
            var createResult = await CreateUnityProjectAsync(configuration, projectPath, progress, cancellationToken)
                .ConfigureAwait(false);

            if (createResult.WasCancelled)
            {
                Report(progress, ProjectCreationStage.Cancelled, "Project creation was cancelled.");
                return ProjectCreationResult.Failure("Cancelled.", ProjectCreationStage.Cancelled);
            }

            if (createResult.TimedOut)
            {
                const string timeoutMessage = "Unity project creation timed out.";
                Report(progress, ProjectCreationStage.Failed, timeoutMessage);
                return ProjectCreationResult.Failure(timeoutMessage, ProjectCreationStage.CreatingUnityProject);
            }

            if (!createResult.Succeeded)
            {
                var error = BuildUnityError(createResult);
                Report(progress, ProjectCreationStage.Failed, error, error);
                return ProjectCreationResult.Failure(error, ProjectCreationStage.CreatingUnityProject);
            }

            if (!VerifyUnityProjectLayout(projectPath))
            {
                const string layoutError =
                    "Unity process finished but the project is incomplete (Assets/Packages/ProjectSettings missing).";
                Report(progress, ProjectCreationStage.Failed, layoutError);
                return ProjectCreationResult.Failure(layoutError, ProjectCreationStage.CreatingUnityProject);
            }

            Report(progress, ProjectCreationStage.GeneratingFolderStructure, "Generating folder structure…");
            var structureLog = new Progress<string>(line =>
                Report(progress, ProjectCreationStage.GeneratingFolderStructure, line, line));
            await _folderStructureGenerator
                .CreateFoldersAsync(projectPath, configuration.Folders, structureLog, cancellationToken)
                .ConfigureAwait(false);

            Report(progress, ProjectCreationStage.GeneratingConfigurationFiles, "Generating configuration files…");
            var configLog = new Progress<string>(line =>
                Report(progress, ProjectCreationStage.GeneratingConfigurationFiles, line, line));
            await _folderStructureGenerator
                .CreateOptionalFilesAsync(projectPath, configuration, configLog, cancellationToken)
                .ConfigureAwait(false);

            Report(progress, ProjectCreationStage.SavingProjectInformation, "Saving project information…");
            await _projectHistoryService.AddAsync(
                new ProjectHistoryEntry
                {
                    ProjectName = configuration.ProjectName.Trim(),
                    CompanyName = configuration.CompanyName.Trim(),
                    Namespace = configuration.ProjectNamespace.Trim(),
                    UnityVersion = configuration.UnityVersion,
                    Template = configuration.Template?.DisplayName ?? string.Empty,
                    ProjectPath = projectPath,
                    CreatedAt = DateTimeOffset.UtcNow
                },
                cancellationToken).ConfigureAwait(false);

            Report(progress, ProjectCreationStage.Completed, "Project created successfully.");
            return ProjectCreationResult.Success(projectPath);
        }
        catch (OperationCanceledException)
        {
            Report(progress, ProjectCreationStage.Cancelled, "Project creation was cancelled.");
            return ProjectCreationResult.Failure("Cancelled.", ProjectCreationStage.Cancelled);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _logger.LogError(ex, "Project creation failed for {Path}", projectPath);
            Report(progress, ProjectCreationStage.Failed, ex.Message);
            return ProjectCreationResult.Failure(ex.Message, ProjectCreationStage.Failed);
        }
    }

    private async Task<ProcessExecutionResult> CreateUnityProjectAsync(
        NewProjectConfiguration configuration,
        string projectPath,
        IProgress<ProjectCreationProgress>? progress,
        CancellationToken cancellationToken)
    {
        var arguments = new List<string>
        {
            "-batchmode",
            "-nographics",
            "-quit",
            "-logfile",
            "-"
        };

        if (configuration.Template is { UsesDefaultEmptyProject: false, PackagePath: { } packagePath } &&
            _fileSystem.FileExists(packagePath))
        {
            arguments.Add("-cloneFromTemplate");
            arguments.Add(packagePath);
        }

        arguments.Add("-createProject");
        arguments.Add(projectPath);

        var outputProgress = new Progress<string>(line =>
            Report(progress, ProjectCreationStage.CreatingUnityProject, "Creating Unity project…", line));

        return await _processRunner.RunAsync(
            new ProcessStartRequest
            {
                FileName = configuration.UnityEditorPath,
                Arguments = arguments,
                Timeout = CreateProjectTimeout
            },
            outputProgress,
            cancellationToken).ConfigureAwait(false);
    }

    private bool VerifyUnityProjectLayout(string projectPath) =>
        _fileSystem.DirectoryExists(Path.Combine(projectPath, "Assets")) &&
        _fileSystem.DirectoryExists(Path.Combine(projectPath, "Packages")) &&
        _fileSystem.DirectoryExists(Path.Combine(projectPath, "ProjectSettings"));

    private static string BuildUnityError(ProcessExecutionResult result)
    {
        if (!string.IsNullOrWhiteSpace(result.StandardError))
        {
            return $"Unity exited with code {result.ExitCode}: {TrimForDisplay(result.StandardError)}";
        }

        if (!string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            return $"Unity exited with code {result.ExitCode}: {TrimForDisplay(result.StandardOutput)}";
        }

        return $"Unity exited with code {result.ExitCode}.";
    }

    private static string TrimForDisplay(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= 500 ? trimmed : trimmed[^500..];
    }

    private static void Report(
        IProgress<ProjectCreationProgress>? progress,
        ProjectCreationStage stage,
        string message,
        string? logLine = null) =>
        progress?.Report(new ProjectCreationProgress
        {
            Stage = stage,
            Message = message,
            LogLine = logLine
        });
}
