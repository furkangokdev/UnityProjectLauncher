using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Workflows;

public sealed class GitHubProjectWorkflowService : IProjectWorkflowService
{
    private readonly IGitHubAuthenticationService _authenticationService;
    private readonly IGitHubRepositoryService _repositoryService;
    private readonly IGitHubTemplateService _templateService;
    private readonly IRepositoryCloneService _cloneService;
    private readonly IProjectDetectionService _projectDetectionService;
    private readonly IProjectHistoryService _projectHistoryService;
    private readonly IGitService _gitService;
    private readonly ILogger<GitHubProjectWorkflowService> _logger;

    public GitHubProjectWorkflowService(
        IGitHubAuthenticationService authenticationService,
        IGitHubRepositoryService repositoryService,
        IGitHubTemplateService templateService,
        IRepositoryCloneService cloneService,
        IProjectDetectionService projectDetectionService,
        IProjectHistoryService projectHistoryService,
        IGitService gitService,
        ILogger<GitHubProjectWorkflowService> logger)
    {
        _authenticationService = authenticationService;
        _repositoryService = repositoryService;
        _templateService = templateService;
        _cloneService = cloneService;
        _projectDetectionService = projectDetectionService;
        _projectHistoryService = projectHistoryService;
        _gitService = gitService;
        _logger = logger;
    }

    public async Task<GitHubWorkflowResult> RunGitHubFirstWorkflowAsync(
        GitHubWorkflowOptions options,
        IProgress<GitHubWorkflowProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        string? repositoryUrl = null;
        string? localPath = null;
        string? repositoryFullName = null;

        try
        {
            Report(progress, GitHubWorkflowStage.CheckingGitHubCli, "Checking GitHub CLI…");
            var env = await _authenticationService.DetectEnvironmentAsync(cancellationToken).ConfigureAwait(false);
            if (!env.IsCliInstalled)
            {
                return Fail(env.InstallGuidance ?? "GitHub CLI is not installed.", GitHubWorkflowStage.CheckingGitHubCli);
            }

            Report(progress, GitHubWorkflowStage.VerifyingAuthentication, "Verifying GitHub authentication…");
            if (!env.IsAuthenticated)
            {
                return Fail(
                    env.AuthGuidance ?? "GitHub authentication is required.",
                    GitHubWorkflowStage.VerifyingAuthentication);
            }

            var user = env.AuthenticatedUser
                       ?? await _authenticationService.GetAuthenticatedUserAsync(cancellationToken).ConfigureAwait(false)
                       ?? throw new InvalidOperationException("GitHub authentication is required.");

            Report(
                progress,
                GitHubWorkflowStage.VerifyingAuthentication,
                $"Authenticated as {user}",
                user);

            var gitEnv = await _gitService.DetectEnvironmentAsync(cancellationToken).ConfigureAwait(false);
            if (!gitEnv.IsInstalled)
            {
                return Fail(gitEnv.InstallGuidance ?? "Git is required to clone repositories.", GitHubWorkflowStage.CloningRepository);
            }

            Report(progress, GitHubWorkflowStage.PreparingDestination, "Preparing destination…");
            localPath = BuildLocalPath(options);
            if (Directory.Exists(localPath) && Directory.EnumerateFileSystemEntries(localPath).Any())
            {
                return Fail(
                    $"Local folder already exists and is not empty: {localPath}",
                    GitHubWorkflowStage.PreparingDestination);
            }

            switch (options.SourceKind)
            {
                case GitHubWorkflowSourceKind.TemplateRepository:
                {
                    if (string.IsNullOrWhiteSpace(options.TemplateFullName))
                    {
                        return Fail("Select a GitHub template repository.", GitHubWorkflowStage.PreparingDestination);
                    }

                    if (!RepositoryNameValidator.IsValid(options.RepositoryName, out var nameError))
                    {
                        return Fail(nameError!, GitHubWorkflowStage.PreparingDestination);
                    }

                    var destinationOwner = string.IsNullOrWhiteSpace(options.DestinationOwner)
                        ? user
                        : options.DestinationOwner.Trim();
                    repositoryFullName = $"{destinationOwner}/{options.RepositoryName.Trim()}";

                    Report(
                        progress,
                        GitHubWorkflowStage.CreatingRepositoryFromTemplate,
                        $"Creating repository from template {options.TemplateFullName}…");

                    repositoryUrl = await _templateService.CreateRepositoryFromTemplateAsync(
                        options.TemplateFullName,
                        new GitSetupOptions
                        {
                            RepositoryName = options.RepositoryName.Trim(),
                            Description = options.Description,
                            Visibility = options.Visibility,
                            DestinationOwner = destinationOwner,
                            ConfirmOverwriteRemote = options.AllowReuseExistingDestinationRepository
                        },
                        cancellationToken).ConfigureAwait(false);
                    break;
                }
                case GitHubWorkflowSourceKind.ExistingRepository:
                case GitHubWorkflowSourceKind.RepositoryUrl:
                {
                    if (!TryResolveSource(options, out var reference, out var resolveError))
                    {
                        return Fail(resolveError!, GitHubWorkflowStage.PreparingDestination);
                    }

                    repositoryFullName = reference.FullName;
                    var remote = await _repositoryService
                        .GetRepositoryAsync(reference.Owner, reference.Name, cancellationToken)
                        .ConfigureAwait(false);
                    if (remote is null && options.SourceKind == GitHubWorkflowSourceKind.ExistingRepository)
                    {
                        return Fail(
                            $"Repository '{reference.FullName}' was not found or is not accessible.",
                            GitHubWorkflowStage.PreparingDestination);
                    }

                    repositoryUrl = remote?.Url ?? reference.HttpsUrl;
                    break;
                }
                default:
                    return Fail("Unknown GitHub source selection.", GitHubWorkflowStage.PreparingDestination);
            }

            Report(progress, GitHubWorkflowStage.CloningRepository, $"Cloning {repositoryUrl}…", repositoryUrl);
            await _cloneService.CloneAsync(
                repositoryUrl!,
                localPath,
                new Progress<string>(line => Report(progress, GitHubWorkflowStage.CloningRepository, line, line)),
                cancellationToken).ConfigureAwait(false);

            Report(progress, GitHubWorkflowStage.DetectingProject, "Detecting Unity project…");
            var detection = _projectDetectionService.DetectUnityProject(localPath);
            if (!detection.IsUnityProject)
            {
                Report(
                    progress,
                    GitHubWorkflowStage.DetectingProject,
                    detection.Warning ?? "Not a Unity project.",
                    detection.Warning);
            }
            else
            {
                Report(
                    progress,
                    GitHubWorkflowStage.DetectingProject,
                    $"Detected Unity {detection.DetectedVersion ?? "unknown"}",
                    detection.DetectedVersion);
            }

            Report(progress, GitHubWorkflowStage.MatchingUnityEditor, "Matching installed Unity Editor…");
            var editorPath = await _projectDetectionService
                .FindMatchingEditorPathAsync(detection.DetectedVersion, cancellationToken)
                .ConfigureAwait(false);
            string? editorVersion = detection.DetectedVersion;
            if (editorPath is null && detection.IsUnityProject)
            {
                Report(
                    progress,
                    GitHubWorkflowStage.MatchingUnityEditor,
                    "No matching Unity Editor is installed locally.");
            }

            Report(progress, GitHubWorkflowStage.SavingHistory, "Saving project history…");
            await _projectHistoryService.AddAsync(
                new ProjectHistoryEntry
                {
                    ProjectName = Path.GetFileName(localPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                    UnityVersion = detection.DetectedVersion ?? string.Empty,
                    Template = options.SourceKind == GitHubWorkflowSourceKind.TemplateRepository
                        ? options.TemplateFullName ?? "GitHub template"
                        : "GitHub clone",
                    ProjectPath = localPath,
                    CreatedAt = DateTimeOffset.UtcNow,
                    GitEnabled = true,
                    GitHubEnabled = true,
                    RepositoryUrl = repositoryUrl,
                    RepositoryVisibility = options.Visibility.ToString(),
                    BranchName = null,
                    LastSynchronizationStatus = "Cloned"
                },
                cancellationToken).ConfigureAwait(false);

            Report(progress, GitHubWorkflowStage.Completed, "GitHub project setup completed.");
            return GitHubWorkflowResult.Success(
                repositoryUrl!,
                repositoryFullName ?? repositoryUrl!,
                localPath,
                detection,
                editorPath,
                editorVersion);
        }
        catch (OperationCanceledException)
        {
            Report(progress, GitHubWorkflowStage.Cancelled, "Workflow cancelled.");
            return GitHubWorkflowResult.Failure(
                "Cancelled.",
                GitHubWorkflowStage.Cancelled,
                repositoryUrl,
                localPath,
                syncStatus: "Cancelled");
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "GitHub-first workflow failed");
            var stage = GuessStage(ex.Message);
            Report(progress, GitHubWorkflowStage.Failed, ProcessLogRedactor.Redact(ex.Message));
            return GitHubWorkflowResult.Failure(
                ProcessLogRedactor.Redact(ex.Message),
                stage,
                repositoryUrl,
                localPath,
                syncStatus: "Failed");
        }
    }

    private static bool TryResolveSource(
        GitHubWorkflowOptions options,
        out RepositoryReference reference,
        out string? error)
    {
        reference = null!;
        error = null;

        if (options.SourceKind == GitHubWorkflowSourceKind.ExistingRepository &&
            !string.IsNullOrWhiteSpace(options.SourceRepositoryFullName))
        {
            return RepositoryUrlParser.TryParse(options.SourceRepositoryFullName, out reference!, out error);
        }

        if (!string.IsNullOrWhiteSpace(options.SourceRepositoryUrl))
        {
            return RepositoryUrlParser.TryParse(options.SourceRepositoryUrl, out reference!, out error);
        }

        if (!string.IsNullOrWhiteSpace(options.SourceRepositoryFullName))
        {
            return RepositoryUrlParser.TryParse(options.SourceRepositoryFullName, out reference!, out error);
        }

        error = "Select a repository or enter a GitHub URL.";
        return false;
    }

    private static string BuildLocalPath(GitHubWorkflowOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.LocalParentFolder))
        {
            throw new InvalidOperationException("Local destination folder is required.");
        }

        var folderName = string.IsNullOrWhiteSpace(options.LocalFolderName)
            ? (string.IsNullOrWhiteSpace(options.RepositoryName) ? "unity-project" : options.RepositoryName.Trim())
            : options.LocalFolderName.Trim();

        return Path.GetFullPath(Path.Combine(options.LocalParentFolder.Trim(), folderName));
    }

    private static GitHubWorkflowStage GuessStage(string message)
    {
        if (message.Contains("auth", StringComparison.OrdinalIgnoreCase))
        {
            return GitHubWorkflowStage.VerifyingAuthentication;
        }

        if (message.Contains("template", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("already exists", StringComparison.OrdinalIgnoreCase))
        {
            return GitHubWorkflowStage.CreatingRepositoryFromTemplate;
        }

        if (message.Contains("clone", StringComparison.OrdinalIgnoreCase))
        {
            return GitHubWorkflowStage.CloningRepository;
        }

        return GitHubWorkflowStage.Failed;
    }

    private static GitHubWorkflowResult Fail(string error, GitHubWorkflowStage stage) =>
        GitHubWorkflowResult.Failure(error, stage);

    private static void Report(
        IProgress<GitHubWorkflowProgress>? progress,
        GitHubWorkflowStage stage,
        string message,
        string? logLine = null) =>
        progress?.Report(new GitHubWorkflowProgress
        {
            Stage = stage,
            Message = message,
            LogLine = logLine is null ? null : ProcessLogRedactor.Redact(logLine)
        });
}
