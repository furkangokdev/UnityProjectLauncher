using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.App.Services;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.App.ViewModels.Wizard;

public sealed partial class GitHubProjectWizardViewModel : ViewModelBase
{
    private readonly IGitHubAuthenticationService _authenticationService;
    private readonly IGitHubRepositoryService _repositoryService;
    private readonly IGitHubTemplateService _templateService;
    private readonly IProjectWorkflowService _workflowService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IExternalApplicationService _externalApplicationService;
    private readonly ILogger<GitHubProjectWizardViewModel> _logger;

    private CancellationTokenSource? _workflowCts;
    private bool _repositoryNameManuallyEdited;

    public event EventHandler? ExitRequested;

    public GitHubProjectWizardViewModel(
        IGitHubAuthenticationService authenticationService,
        IGitHubRepositoryService repositoryService,
        IGitHubTemplateService templateService,
        IProjectWorkflowService workflowService,
        IFileDialogService fileDialogService,
        IExternalApplicationService externalApplicationService,
        ILogger<GitHubProjectWizardViewModel> logger)
    {
        _authenticationService = authenticationService;
        _repositoryService = repositoryService;
        _templateService = templateService;
        _workflowService = workflowService;
        _fileDialogService = fileDialogService;
        _externalApplicationService = externalApplicationService;
        _logger = logger;
        ResetWizard();
    }

    public string Title => "Start from GitHub";

    public ObservableCollection<GitHubRepositoryItemViewModel> TemplateRepositories { get; } = [];
    public ObservableCollection<GitHubRepositoryItemViewModel> ExistingRepositories { get; } = [];
    public ObservableCollection<string> OwnerLogins { get; } = [];
    public ObservableCollection<string> Logs { get; } = [];

    [ObservableProperty] private GitHubWizardStep _currentStep = GitHubWizardStep.Authentication;
    [ObservableProperty] private string? _gitHubStatusMessage;
    [ObservableProperty] private string? _authenticatedUser;
    [ObservableProperty] private bool _isCliAvailable;
    [ObservableProperty] private bool _isAuthenticated;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string? _validationMessage;

    [ObservableProperty] private GitHubWorkflowSourceKind _sourceKind = GitHubWorkflowSourceKind.TemplateRepository;
    [ObservableProperty] private string _templateSearch = string.Empty;
    [ObservableProperty] private string _repositorySearch = string.Empty;
    [ObservableProperty] private string _repositoryUrlInput = string.Empty;
    [ObservableProperty] private GitHubRepositoryItemViewModel? _selectedTemplate;
    [ObservableProperty] private GitHubRepositoryItemViewModel? _selectedRepository;

    [ObservableProperty] private string _repositoryName = string.Empty;
    [ObservableProperty] private string _repositoryDescription = string.Empty;
    [ObservableProperty] private bool _isPrivateRepository = true;
    [ObservableProperty] private string? _selectedOwner;
    [ObservableProperty] private string _localParentFolder = string.Empty;
    [ObservableProperty] private string _localFolderName = string.Empty;

    [ObservableProperty] private string _progressMessage = string.Empty;
    [ObservableProperty] private string _progressStageLabel = string.Empty;
    [ObservableProperty] private GitHubWorkflowStage _workflowStage = GitHubWorkflowStage.NotStarted;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private bool _canRetry;

    [ObservableProperty] private string _completedRepositoryName = string.Empty;
    [ObservableProperty] private string? _completedRepositoryUrl;
    [ObservableProperty] private string _completedLocalPath = string.Empty;
    [ObservableProperty] private string? _completedUnityVersion;
    [ObservableProperty] private string? _completedEditorPath;
    [ObservableProperty] private string? _completedWarning;
    [ObservableProperty] private string _completedStatus = string.Empty;
    [ObservableProperty] private bool _completedIsUnityProject;

    public bool IsAuthenticationStep => CurrentStep == GitHubWizardStep.Authentication;
    public bool IsSourceStep => CurrentStep == GitHubWizardStep.Source;
    public bool IsDestinationStep => CurrentStep == GitHubWizardStep.Destination;
    public bool IsLocalSetupStep => CurrentStep == GitHubWizardStep.LocalSetup;
    public bool IsProgressStep => CurrentStep == GitHubWizardStep.Progress;
    public bool IsCompletedStep => CurrentStep == GitHubWizardStep.Completed;

    public bool ShowWizardChrome => CurrentStep is GitHubWizardStep.Authentication
        or GitHubWizardStep.Source
        or GitHubWizardStep.Destination
        or GitHubWizardStep.LocalSetup;

    public bool CanGoBack => ShowWizardChrome && CurrentStep > GitHubWizardStep.Authentication && !IsBusy;
    public bool CanGoNext => ShowWizardChrome && CurrentStep < GitHubWizardStep.LocalSetup && !IsBusy;
    public bool CanStart => CurrentStep == GitHubWizardStep.LocalSetup && !IsBusy;
    public bool CanCancelWorkflow => IsBusy && CurrentStep == GitHubWizardStep.Progress;

    public bool CanLeaveProgress =>
        CurrentStep == GitHubWizardStep.Progress &&
        !IsBusy &&
        (!string.IsNullOrWhiteSpace(ErrorMessage) || WorkflowStage is GitHubWorkflowStage.Cancelled or GitHubWorkflowStage.Failed);

    public bool IsTemplateSource => SourceKind == GitHubWorkflowSourceKind.TemplateRepository;
    public bool IsExistingSource => SourceKind == GitHubWorkflowSourceKind.ExistingRepository;
    public bool IsUrlSource => SourceKind == GitHubWorkflowSourceKind.RepositoryUrl;
    public bool ShowDestinationRepositorySettings => IsTemplateSource;

    public bool IsPublicRepository
    {
        get => !IsPrivateRepository;
        set
        {
            if (value == IsPublicRepository)
            {
                return;
            }

            IsPrivateRepository = !value;
            OnPropertyChanged();
        }
    }

    public string StepTitle => CurrentStep switch
    {
        GitHubWizardStep.Authentication => "GitHub authentication",
        GitHubWizardStep.Source => "Source selection",
        GitHubWizardStep.Destination => "Destination repository",
        GitHubWizardStep.LocalSetup => "Local setup",
        GitHubWizardStep.Progress => "Setting up project",
        GitHubWizardStep.Completed => "Project ready",
        _ => Title
    };

    public bool CanOpenFolder =>
        _externalApplicationService.CanOpenFolder && !string.IsNullOrWhiteSpace(CompletedLocalPath);

    public bool CanOpenGitHub => !string.IsNullOrWhiteSpace(CompletedRepositoryUrl);

    public bool CanOpenWithUnity =>
        _externalApplicationService.CanOpenWithUnity &&
        !string.IsNullOrWhiteSpace(CompletedEditorPath) &&
        !string.IsNullOrWhiteSpace(CompletedLocalPath);

    public bool CanOpenWithRider =>
        _externalApplicationService.CanOpenWithRider && !string.IsNullOrWhiteSpace(CompletedLocalPath);

    public bool CanOpenWithCursor =>
        _externalApplicationService.CanOpenWithCursor && !string.IsNullOrWhiteSpace(CompletedLocalPath);

    partial void OnCurrentStepChanged(GitHubWizardStep value)
    {
        OnPropertyChanged(nameof(IsAuthenticationStep));
        OnPropertyChanged(nameof(IsSourceStep));
        OnPropertyChanged(nameof(IsDestinationStep));
        OnPropertyChanged(nameof(IsLocalSetupStep));
        OnPropertyChanged(nameof(IsProgressStep));
        OnPropertyChanged(nameof(IsCompletedStep));
        OnPropertyChanged(nameof(ShowWizardChrome));
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoNext));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanCancelWorkflow));
        OnPropertyChanged(nameof(StepTitle));
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoNext));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanCancelWorkflow));
        OnPropertyChanged(nameof(CanLeaveProgress));
    }

    partial void OnWorkflowStageChanged(GitHubWorkflowStage value) =>
        OnPropertyChanged(nameof(CanLeaveProgress));

    partial void OnErrorMessageChanged(string? value) =>
        OnPropertyChanged(nameof(CanLeaveProgress));

    partial void OnSourceKindChanged(GitHubWorkflowSourceKind value)
    {
        OnPropertyChanged(nameof(IsTemplateSource));
        OnPropertyChanged(nameof(IsExistingSource));
        OnPropertyChanged(nameof(IsUrlSource));
        OnPropertyChanged(nameof(ShowDestinationRepositorySettings));
    }

    partial void OnIsPrivateRepositoryChanged(bool value) => OnPropertyChanged(nameof(IsPublicRepository));

    partial void OnCompletedLocalPathChanged(string value)
    {
        OnPropertyChanged(nameof(CanOpenFolder));
        OnPropertyChanged(nameof(CanOpenWithUnity));
        OnPropertyChanged(nameof(CanOpenWithRider));
        OnPropertyChanged(nameof(CanOpenWithCursor));
    }

    partial void OnCompletedRepositoryUrlChanged(string? value) => OnPropertyChanged(nameof(CanOpenGitHub));

    partial void OnCompletedEditorPathChanged(string? value) => OnPropertyChanged(nameof(CanOpenWithUnity));

    partial void OnSelectedTemplateChanged(GitHubRepositoryItemViewModel? value)
    {
        if (!_repositoryNameManuallyEdited && value is not null)
        {
            RepositoryName = RepositoryNameValidator.SuggestFromProjectName(value.Name);
            LocalFolderName = RepositoryName;
        }

        if (value is not null && string.IsNullOrWhiteSpace(RepositoryDescription))
        {
            RepositoryDescription = value.Description ?? string.Empty;
        }
    }

    partial void OnSelectedRepositoryChanged(GitHubRepositoryItemViewModel? value)
    {
        if (value is null)
        {
            return;
        }

        if (!_repositoryNameManuallyEdited)
        {
            LocalFolderName = value.Name;
        }

        RepositoryUrlInput = value.Url;
    }

    partial void OnRepositoryNameChanged(string value)
    {
        if (!_repositoryNameManuallyEdited && IsTemplateSource)
        {
            LocalFolderName = value;
        }
    }

    public void ResetWizard()
    {
        _workflowCts?.Cancel();
        _workflowCts = null;
        _repositoryNameManuallyEdited = false;
        CurrentStep = GitHubWizardStep.Authentication;
        ValidationMessage = null;
        ErrorMessage = null;
        CanRetry = false;
        Logs.Clear();
        TemplateRepositories.Clear();
        ExistingRepositories.Clear();
        OwnerLogins.Clear();
        SourceKind = GitHubWorkflowSourceKind.TemplateRepository;
        TemplateSearch = string.Empty;
        RepositorySearch = string.Empty;
        RepositoryUrlInput = string.Empty;
        SelectedTemplate = null;
        SelectedRepository = null;
        RepositoryName = string.Empty;
        RepositoryDescription = string.Empty;
        IsPrivateRepository = true;
        SelectedOwner = null;
        LocalParentFolder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        LocalFolderName = string.Empty;
        ProgressMessage = string.Empty;
        ProgressStageLabel = string.Empty;
        WorkflowStage = GitHubWorkflowStage.NotStarted;
        CompletedRepositoryName = string.Empty;
        CompletedRepositoryUrl = null;
        CompletedLocalPath = string.Empty;
        CompletedUnityVersion = null;
        CompletedEditorPath = null;
        CompletedWarning = null;
        CompletedStatus = string.Empty;
        CompletedIsUnityProject = false;
        IsBusy = false;
    }

    [RelayCommand]
    private async Task InitializeAsync()
    {
        await RefreshAuthenticationAsync();
    }

    [RelayCommand]
    private async Task RefreshAuthenticationAsync()
    {
        try
        {
            IsBusy = true;
            ValidationMessage = null;
            var env = await _authenticationService.DetectEnvironmentAsync();
            IsCliAvailable = env.IsCliInstalled;
            IsAuthenticated = env.IsAuthenticated;
            AuthenticatedUser = env.AuthenticatedUser;
            GitHubStatusMessage = !env.IsCliInstalled
                ? env.InstallGuidance
                : env.IsAuthenticated
                    ? $"Signed in as {env.AuthenticatedUser}"
                    : env.AuthGuidance;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to detect GitHub environment");
            GitHubStatusMessage = "Unable to detect GitHub CLI environment.";
            IsCliAvailable = false;
            IsAuthenticated = false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SignInAsync()
    {
        try
        {
            IsBusy = true;
            ValidationMessage = null;
            var ok = await _authenticationService.LoginAsync(
                new Progress<string>(line =>
                {
                    Logs.Add(line);
                    GitHubStatusMessage = line;
                }));
            if (!ok)
            {
                ValidationMessage = "GitHub sign-in did not complete.";
            }

            await RefreshAuthenticationAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RefreshTemplatesAsync()
    {
        try
        {
            IsBusy = true;
            var templates = await _templateService.ListTemplateRepositoriesAsync(TemplateSearch);
            TemplateRepositories.Clear();
            foreach (var template in templates)
            {
                TemplateRepositories.Add(new GitHubRepositoryItemViewModel(template));
            }
        }
        catch (Exception ex)
        {
            ValidationMessage = ProcessLogRedactor.Redact(ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RefreshRepositoriesAsync()
    {
        try
        {
            IsBusy = true;
            var repos = await _repositoryService.ListRepositoriesAsync(RepositorySearch);
            ExistingRepositories.Clear();
            foreach (var repo in repos)
            {
                ExistingRepositories.Add(new GitHubRepositoryItemViewModel(repo));
            }
        }
        catch (Exception ex)
        {
            ValidationMessage = ProcessLogRedactor.Redact(ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void MarkRepositoryNameEdited() => _repositoryNameManuallyEdited = true;

    [RelayCommand]
    private void BrowseLocalFolder()
    {
        var selected = _fileDialogService.BrowseForFolder(LocalParentFolder);
        if (!string.IsNullOrWhiteSpace(selected))
        {
            LocalParentFolder = selected;
        }
    }

    [RelayCommand]
    private async Task NextAsync()
    {
        if (!await ValidateCurrentStepAsync())
        {
            return;
        }

        CurrentStep++;
        await OnEnteredStepAsync();
    }

    [RelayCommand]
    private void Back()
    {
        if (CurrentStep <= GitHubWizardStep.Authentication || IsBusy)
        {
            return;
        }

        ValidationMessage = null;
        CurrentStep--;
    }

    [RelayCommand]
    private void CancelWizard()
    {
        if (IsBusy)
        {
            _workflowCts?.Cancel();
            return;
        }

        ResetWizard();
        ExitRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task StartWorkflowAsync()
    {
        if (!await ValidateCurrentStepAsync())
        {
            return;
        }

        CurrentStep = GitHubWizardStep.Progress;
        await RunWorkflowAsync(allowReuse: false);
    }

    [RelayCommand]
    private async Task RetryAsync()
    {
        CurrentStep = GitHubWizardStep.Progress;
        await RunWorkflowAsync(allowReuse: true);
    }

    [RelayCommand]
    private void Finish()
    {
        ResetWizard();
        ExitRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void OpenGitHub()
    {
        if (!string.IsNullOrWhiteSpace(CompletedRepositoryUrl))
        {
            _externalApplicationService.OpenUrl(CompletedRepositoryUrl);
        }
    }

    [RelayCommand]
    private void OpenFolder()
    {
        if (!string.IsNullOrWhiteSpace(CompletedLocalPath))
        {
            _externalApplicationService.OpenFolder(CompletedLocalPath);
        }
    }

    [RelayCommand]
    private void OpenWithUnity()
    {
        if (!string.IsNullOrWhiteSpace(CompletedEditorPath) && !string.IsNullOrWhiteSpace(CompletedLocalPath))
        {
            _externalApplicationService.OpenWithUnity(CompletedEditorPath, CompletedLocalPath);
        }
    }

    [RelayCommand]
    private void OpenWithRider()
    {
        if (!string.IsNullOrWhiteSpace(CompletedLocalPath))
        {
            _externalApplicationService.OpenWithRider(CompletedLocalPath);
        }
    }

    [RelayCommand]
    private void OpenWithCursor()
    {
        if (!string.IsNullOrWhiteSpace(CompletedLocalPath))
        {
            _externalApplicationService.OpenWithCursor(CompletedLocalPath);
        }
    }

    private async Task OnEnteredStepAsync()
    {
        ValidationMessage = null;
        if (CurrentStep == GitHubWizardStep.Source)
        {
            if (IsTemplateSource && TemplateRepositories.Count == 0)
            {
                await RefreshTemplatesAsync();
            }

            if (IsExistingSource && ExistingRepositories.Count == 0)
            {
                await RefreshRepositoriesAsync();
            }
        }

        if (CurrentStep == GitHubWizardStep.Destination)
        {
            await LoadOwnersAsync();
            if (string.IsNullOrWhiteSpace(LocalFolderName) && !string.IsNullOrWhiteSpace(RepositoryName))
            {
                LocalFolderName = RepositoryName;
            }
        }

        if (CurrentStep == GitHubWizardStep.LocalSetup)
        {
            if (string.IsNullOrWhiteSpace(LocalFolderName))
            {
                LocalFolderName = IsTemplateSource
                    ? RepositoryName
                    : SelectedRepository?.Name
                      ?? (RepositoryUrlParser.TryParse(RepositoryUrlInput, out var reference, out _)
                          ? reference!.Name
                          : "unity-project");
            }
        }
    }

    private async Task LoadOwnersAsync()
    {
        try
        {
            var owners = await _repositoryService.ListOwnerLoginsAsync();
            OwnerLogins.Clear();
            foreach (var owner in owners)
            {
                OwnerLogins.Add(owner);
            }

            SelectedOwner ??= AuthenticatedUser ?? owners.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Unable to load GitHub owners");
            if (!string.IsNullOrWhiteSpace(AuthenticatedUser))
            {
                OwnerLogins.Clear();
                OwnerLogins.Add(AuthenticatedUser);
                SelectedOwner = AuthenticatedUser;
            }
        }
    }

    private async Task<bool> ValidateCurrentStepAsync()
    {
        ValidationMessage = null;
        switch (CurrentStep)
        {
            case GitHubWizardStep.Authentication:
                if (!IsCliAvailable)
                {
                    ValidationMessage = GitHubStatusMessage ?? "Install GitHub CLI to continue.";
                    return false;
                }

                if (!IsAuthenticated)
                {
                    ValidationMessage = "Sign in to GitHub before continuing.";
                    return false;
                }

                return true;

            case GitHubWizardStep.Source:
                return SourceKind switch
                {
                    GitHubWorkflowSourceKind.TemplateRepository when SelectedTemplate is null =>
                        FailValidation("Select a template repository."),
                    GitHubWorkflowSourceKind.ExistingRepository when SelectedRepository is null =>
                        FailValidation("Select an existing repository."),
                    GitHubWorkflowSourceKind.RepositoryUrl when
                        !RepositoryUrlParser.TryParse(RepositoryUrlInput, out _, out var urlError) =>
                        FailValidation(urlError!),
                    _ => true
                };

            case GitHubWizardStep.Destination:
                if (IsTemplateSource)
                {
                    if (!RepositoryNameValidator.IsValid(RepositoryName, out var nameError))
                    {
                        ValidationMessage = nameError;
                        return false;
                    }

                    if (string.IsNullOrWhiteSpace(SelectedOwner))
                    {
                        ValidationMessage = "Select a repository owner.";
                        return false;
                    }
                }

                return true;

            case GitHubWizardStep.LocalSetup:
                if (string.IsNullOrWhiteSpace(LocalParentFolder) || !Directory.Exists(LocalParentFolder))
                {
                    ValidationMessage = "Choose an existing local destination folder.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(LocalFolderName))
                {
                    ValidationMessage = "Local folder name is required.";
                    return false;
                }

                var fullPath = Path.Combine(LocalParentFolder, LocalFolderName.Trim());
                if (Directory.Exists(fullPath) && Directory.EnumerateFileSystemEntries(fullPath).Any())
                {
                    ValidationMessage = $"Folder already exists and is not empty: {fullPath}";
                    return false;
                }

                return true;

            default:
                return true;
        }
    }

    private bool FailValidation(string message)
    {
        ValidationMessage = message;
        return false;
    }

    private async Task RunWorkflowAsync(bool allowReuse)
    {
        _workflowCts?.Cancel();
        _workflowCts = new CancellationTokenSource();
        IsBusy = true;
        CanRetry = false;
        ErrorMessage = null;
        Logs.Clear();

        var options = new GitHubWorkflowOptions
        {
            SourceKind = SourceKind,
            TemplateFullName = SelectedTemplate?.FullName,
            SourceRepositoryFullName = SelectedRepository?.FullName,
            SourceRepositoryUrl = RepositoryUrlInput,
            DestinationOwner = SelectedOwner ?? AuthenticatedUser ?? string.Empty,
            RepositoryName = RepositoryName,
            Description = RepositoryDescription,
            Visibility = IsPrivateRepository ? GitHubVisibility.Private : GitHubVisibility.Public,
            LocalParentFolder = LocalParentFolder,
            LocalFolderName = LocalFolderName,
            AllowReuseExistingDestinationRepository = allowReuse
        };

        try
        {
            var progress = new Progress<GitHubWorkflowProgress>(OnProgress);
            var result = await _workflowService.RunGitHubFirstWorkflowAsync(options, progress, _workflowCts.Token);
            if (result.Succeeded)
            {
                CompletedRepositoryName = result.RepositoryFullName ?? RepositoryName;
                CompletedRepositoryUrl = result.RepositoryUrl;
                CompletedLocalPath = result.LocalPath ?? string.Empty;
                CompletedUnityVersion = result.DetectedUnityVersion;
                CompletedEditorPath = result.RecommendedEditorPath;
                CompletedWarning = result.Warning;
                CompletedStatus = result.SyncStatus;
                CompletedIsUnityProject = result.IsUnityProject;
                CurrentStep = GitHubWizardStep.Completed;
            }
            else
            {
                ErrorMessage = result.ErrorMessage;
                CanRetry = result.FinalStage is not GitHubWorkflowStage.Cancelled;
                WorkflowStage = result.FinalStage;
                CompletedRepositoryUrl = result.RepositoryUrl;
                CompletedLocalPath = result.LocalPath ?? string.Empty;
                // Allow leaving the progress screen after failure or cancellation.
                OnPropertyChanged(nameof(CanLeaveProgress));
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnProgress(GitHubWorkflowProgress progress)
    {
        WorkflowStage = progress.Stage;
        ProgressStageLabel = progress.Stage.ToString();
        ProgressMessage = progress.Message;
        if (!string.IsNullOrWhiteSpace(progress.LogLine))
        {
            Logs.Add(progress.LogLine);
        }
        else if (!string.IsNullOrWhiteSpace(progress.Message))
        {
            Logs.Add(progress.Message);
        }
    }
}
