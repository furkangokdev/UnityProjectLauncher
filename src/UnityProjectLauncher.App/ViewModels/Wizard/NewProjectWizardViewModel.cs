using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.App.Services;
using UnityProjectLauncher.App.ViewModels;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Git;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Projects;
using UnityProjectLauncher.Core.Unity;

namespace UnityProjectLauncher.App.ViewModels.Wizard;

public sealed partial class NewProjectWizardViewModel : ViewModelBase
{
    private readonly IUnityInstallationService _unityInstallationService;
    private readonly IUnityProjectService _unityProjectService;
    private readonly IGitService _gitService;
    private readonly IGitHubService _gitHubService;
    private readonly IGitHubSetupService _gitHubSetupService;
    private readonly IProjectHistoryService _projectHistoryService;
    private readonly ISettingsService _settingsService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IExternalApplicationService _externalApplicationService;
    private readonly MainViewModelNavigator _navigator;
    private readonly ILogger<NewProjectWizardViewModel> _logger;

    private bool _namespaceManuallyEdited;
    private bool _repositoryNameManuallyEdited;
    private CancellationTokenSource? _creationCts;
    private CancellationTokenSource? _signInCts;

    public event EventHandler? ExitRequested;

    public NewProjectWizardViewModel(
        IUnityInstallationService unityInstallationService,
        IUnityProjectService unityProjectService,
        IGitService gitService,
        IGitHubService gitHubService,
        IGitHubSetupService gitHubSetupService,
        IProjectHistoryService projectHistoryService,
        ISettingsService settingsService,
        IFileDialogService fileDialogService,
        IExternalApplicationService externalApplicationService,
        MainViewModelNavigator navigator,
        ILogger<NewProjectWizardViewModel> logger)
    {
        _unityInstallationService = unityInstallationService;
        _unityProjectService = unityProjectService;
        _gitService = gitService;
        _gitHubService = gitHubService;
        _gitHubSetupService = gitHubSetupService;
        _projectHistoryService = projectHistoryService;
        _settingsService = settingsService;
        _fileDialogService = fileDialogService;
        _externalApplicationService = externalApplicationService;
        _navigator = navigator;
        _logger = logger;

        Folders.CollectionChanged += OnFoldersChanged;
        ResetWizardState();
    }

    public string Title => "New Project";

    public ObservableCollection<UnityInstallationItemViewModel> AvailableEditors { get; } = [];
    public ObservableCollection<UnityProjectTemplate> Templates { get; } = [];
    public ObservableCollection<FolderOptionItemViewModel> Folders { get; } = [];
    public ObservableCollection<string> Logs { get; } = [];
    public ObservableCollection<string> FolderPreviewLines { get; } = [];

    [ObservableProperty] private WizardStep _currentStep = WizardStep.ProjectInfo;
    [ObservableProperty] private string _projectName = string.Empty;
    [ObservableProperty] private string _companyName = string.Empty;
    [ObservableProperty] private string _projectNamespace = string.Empty;
    [ObservableProperty] private string _projectLocation = string.Empty;
    [ObservableProperty] private UnityInstallationItemViewModel? _selectedEditor;
    [ObservableProperty] private UnityProjectTemplate? _selectedTemplate;
    [ObservableProperty] private string? _customFolderName;
    [ObservableProperty] private bool _createAssemblyDefinition = true;
    [ObservableProperty] private bool _createReadme = true;
    [ObservableProperty] private bool _createEditorConfig = true;
    [ObservableProperty] private bool _enableGit = true;
    [ObservableProperty] private bool _enableGitHub;
    [ObservableProperty] private string _repositoryName = string.Empty;
    [ObservableProperty] private string _repositoryDescription = string.Empty;
    [ObservableProperty] private bool _isPrivateRepository = true;
    [ObservableProperty] private string _defaultBranch = "main";
    [ObservableProperty] private bool _initializeWithReadme;
    [ObservableProperty] private bool _enableGitLfs;
    [ObservableProperty] private GitIgnorePreset _gitIgnorePreset = GitIgnorePreset.UnityStandard;

    public IReadOnlyList<GitIgnorePreset> GitIgnorePresets { get; } =
    [
        GitIgnorePreset.UnityStandard,
        GitIgnorePreset.UnityMinimal,
        GitIgnorePreset.UnityWithVisualStudio
    ];
    [ObservableProperty] private string? _gitStatusMessage;
    [ObservableProperty] private string? _gitHubStatusMessage;
    [ObservableProperty] private string? _authenticatedGitHubUser;
    [ObservableProperty] private bool _isGitAvailable;
    [ObservableProperty] private bool _isGitHubCliAvailable;
    [ObservableProperty] private bool _isGitHubAuthenticated;
    [ObservableProperty] private bool _isGitLfsAvailable;
    [ObservableProperty] private bool _isAuthenticating;
    [ObservableProperty] private string? _authenticationInstruction;
    [ObservableProperty] private string? _deviceCode;
    [ObservableProperty] private string? _verificationUrl;
    [ObservableProperty] private string? _validationMessage;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isCreating;
    [ObservableProperty] private string _progressMessage = string.Empty;
    [ObservableProperty] private string _progressStageLabel = string.Empty;
    [ObservableProperty] private ProjectCreationStage _currentStage = ProjectCreationStage.NotStarted;
    [ObservableProperty] private GitHubSetupStage _gitHubStage = GitHubSetupStage.NotStarted;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string _completedProjectName = string.Empty;
    [ObservableProperty] private string _completedUnityVersion = string.Empty;
    [ObservableProperty] private string _completedProjectPath = string.Empty;
    [ObservableProperty] private string _completedEditorPath = string.Empty;
    [ObservableProperty] private string? _completedRepositoryUrl;
    [ObservableProperty] private string? _completedSyncStatus;
    [ObservableProperty] private bool _completedGitEnabled;
    [ObservableProperty] private bool _completedGitHubEnabled;
    [ObservableProperty] private bool _canRetryGitHubSetup;

    public bool IsProjectInfoStep => CurrentStep == WizardStep.ProjectInfo;
    public bool IsTemplateStep => CurrentStep == WizardStep.Template;
    public bool IsStructureStep => CurrentStep == WizardStep.Structure;
    public bool IsGitHubStep => CurrentStep == WizardStep.GitHub;
    public bool IsReviewStep => CurrentStep == WizardStep.Review;
    public bool IsProgressStep => CurrentStep == WizardStep.Progress;
    public bool IsCompletedStep => CurrentStep == WizardStep.Completed;

    public bool ShowWizardChrome => CurrentStep is WizardStep.ProjectInfo or WizardStep.Template
        or WizardStep.Structure or WizardStep.GitHub or WizardStep.Review;

    public bool CanGoBack => ShowWizardChrome && CurrentStep > WizardStep.ProjectInfo && !IsBusy;
    public bool CanGoNext => ShowWizardChrome && CurrentStep < WizardStep.Review && !IsBusy;
    public bool CanCreate => CurrentStep == WizardStep.Review && !IsBusy;
    public bool CanCancelCreation => IsCreating;
    public bool ShowGitHubOptions => EnableGitHub;
    public bool CanSignInGitHub => IsGitHubCliAvailable && !IsAuthenticating && !IsBusy;
    public bool CanCancelSignIn => IsAuthenticating;
    public bool ShowDeviceCode => !string.IsNullOrWhiteSpace(DeviceCode);
    public bool ShowVerificationUrl => !string.IsNullOrWhiteSpace(VerificationUrl);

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
        WizardStep.ProjectInfo => "Project information",
        WizardStep.Template => "Unity template",
        WizardStep.Structure => "Project structure",
        WizardStep.GitHub => "Git & GitHub",
        WizardStep.Review => "Review",
        WizardStep.Progress => "Creating project",
        WizardStep.Completed => "Project created",
        _ => Title
    };

    public string ProjectOutputPath =>
        string.IsNullOrWhiteSpace(ProjectLocation) || string.IsNullOrWhiteSpace(ProjectName)
            ? string.Empty
            : Path.Combine(ProjectLocation, ProjectName.Trim());

    public string ReviewSummary
    {
        get
        {
            var builder = new StringBuilder();
            builder.AppendLine($"Name: {ProjectName}");
            builder.AppendLine($"Company: {(string.IsNullOrWhiteSpace(CompanyName) ? "—" : CompanyName)}");
            builder.AppendLine($"Namespace: {ProjectNamespace}");
            builder.AppendLine($"Unity: {SelectedEditor?.Version ?? "—"}");
            builder.AppendLine($"Template: {SelectedTemplate?.DisplayName ?? "—"}");
            builder.AppendLine($"Location: {ProjectOutputPath}");
            builder.AppendLine($"Git: {(EnableGit ? "Enabled" : "Disabled")}");
            builder.AppendLine($"GitHub: {(EnableGitHub ? $"Enabled ({(IsPrivateRepository ? "Private" : "Public")})" : "Disabled")}");
            if (EnableGitHub)
            {
                builder.AppendLine($"Repository: {RepositoryName}");
                builder.AppendLine($"Branch: {DefaultBranch}");
                builder.AppendLine($"Git LFS: {(EnableGitLfs ? "Yes" : "No")}");
            }

            builder.AppendLine($"Assembly Definition: {(CreateAssemblyDefinition ? "Yes" : "No")}");
            builder.AppendLine($"README.md: {(CreateReadme ? "Yes" : "No")}");
            builder.AppendLine($".editorconfig: {(CreateEditorConfig ? "Yes" : "No")}");
            return builder.ToString().TrimEnd();
        }
    }

    public bool CanOpenFolder => _externalApplicationService.CanOpenFolder && !string.IsNullOrWhiteSpace(CompletedProjectPath);
    public bool CanOpenWithUnity => _externalApplicationService.CanOpenWithUnity && File.Exists(CompletedEditorPath);
    public bool CanOpenWithRider => _externalApplicationService.CanOpenWithRider;
    public bool CanOpenWithCursor => _externalApplicationService.CanOpenWithCursor;
    public bool CanOpenGitHubRepository => !string.IsNullOrWhiteSpace(CompletedRepositoryUrl);

    public bool IsIndeterminateProgress
    {
        get
        {
            if (!IsCreating)
            {
                return false;
            }

            var unityBusy = CurrentStage is ProjectCreationStage.CreatingUnityProject
                or ProjectCreationStage.ValidatingConfiguration
                or ProjectCreationStage.GeneratingFolderStructure
                or ProjectCreationStage.GeneratingConfigurationFiles
                or ProjectCreationStage.SavingProjectInformation;

            var gitBusy = GitHubStage is not GitHubSetupStage.NotStarted
                and not GitHubSetupStage.Completed
                and not GitHubSetupStage.Failed
                and not GitHubSetupStage.Cancelled;

            return unityBusy || gitBusy;
        }
    }

    partial void OnCurrentStepChanged(WizardStep value) => NotifyStepProperties();
    partial void OnIsBusyChanged(bool value)
    {
        NotifyStepProperties();
        OnPropertyChanged(nameof(CanSignInGitHub));
        SignInGitHubCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsAuthenticatingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanSignInGitHub));
        OnPropertyChanged(nameof(CanCancelSignIn));
        SignInGitHubCommand.NotifyCanExecuteChanged();
        CancelSignInCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsGitHubCliAvailableChanged(bool value)
    {
        OnPropertyChanged(nameof(CanSignInGitHub));
        SignInGitHubCommand.NotifyCanExecuteChanged();
    }

    partial void OnDeviceCodeChanged(string? value) => OnPropertyChanged(nameof(ShowDeviceCode));

    partial void OnVerificationUrlChanged(string? value) => OnPropertyChanged(nameof(ShowVerificationUrl));
    partial void OnIsCreatingChanged(bool value)
    {
        NotifyStepProperties();
        OnPropertyChanged(nameof(IsIndeterminateProgress));
    }

    partial void OnCurrentStageChanged(ProjectCreationStage value) => OnPropertyChanged(nameof(IsIndeterminateProgress));
    partial void OnGitHubStageChanged(GitHubSetupStage value) => OnPropertyChanged(nameof(IsIndeterminateProgress));
    partial void OnEnableGitHubChanged(bool value)
    {
        if (value)
        {
            EnableGit = true;
        }

        OnPropertyChanged(nameof(ShowGitHubOptions));
        OnPropertyChanged(nameof(ReviewSummary));
    }

    partial void OnEnableGitChanged(bool value)
    {
        if (!value)
        {
            EnableGitHub = false;
        }

        OnPropertyChanged(nameof(ReviewSummary));
    }

    partial void OnProjectNameChanged(string value)
    {
        if (!_namespaceManuallyEdited)
        {
            ProjectNamespace = NamespaceGenerator.FromProjectName(value, CompanyName);
        }

        if (!_repositoryNameManuallyEdited)
        {
            RepositoryName = RepositoryNameValidator.SuggestFromProjectName(value);
        }

        OnPropertyChanged(nameof(ProjectOutputPath));
        OnPropertyChanged(nameof(ReviewSummary));
    }

    partial void OnCompanyNameChanged(string value)
    {
        if (!_namespaceManuallyEdited)
        {
            ProjectNamespace = NamespaceGenerator.FromProjectName(ProjectName, value);
        }

        OnPropertyChanged(nameof(ReviewSummary));
    }

    partial void OnProjectNamespaceChanged(string value) => OnPropertyChanged(nameof(ReviewSummary));
    partial void OnProjectLocationChanged(string value)
    {
        OnPropertyChanged(nameof(ProjectOutputPath));
        OnPropertyChanged(nameof(ReviewSummary));
    }

    partial void OnSelectedEditorChanged(UnityInstallationItemViewModel? value)
    {
        OnPropertyChanged(nameof(ReviewSummary));
        _ = LoadTemplatesAsync();
    }

    partial void OnSelectedTemplateChanged(UnityProjectTemplate? value) => OnPropertyChanged(nameof(ReviewSummary));
    partial void OnCreateAssemblyDefinitionChanged(bool value) => OnPropertyChanged(nameof(ReviewSummary));
    partial void OnCreateReadmeChanged(bool value) => OnPropertyChanged(nameof(ReviewSummary));
    partial void OnCreateEditorConfigChanged(bool value) => OnPropertyChanged(nameof(ReviewSummary));
    partial void OnRepositoryNameChanged(string value) => OnPropertyChanged(nameof(ReviewSummary));
    partial void OnIsPrivateRepositoryChanged(bool value)
    {
        OnPropertyChanged(nameof(IsPublicRepository));
        OnPropertyChanged(nameof(ReviewSummary));
    }

    partial void OnDefaultBranchChanged(string value) => OnPropertyChanged(nameof(ReviewSummary));
    partial void OnEnableGitLfsChanged(bool value) => OnPropertyChanged(nameof(ReviewSummary));

    partial void OnGitIgnorePresetChanged(GitIgnorePreset value) => OnPropertyChanged(nameof(ReviewSummary));

    [RelayCommand]
    private async Task InitializeAsync()
    {
        if (CurrentStep == WizardStep.Progress && IsCreating)
        {
            return;
        }

        await LoadEditorsAsync();
        await RefreshGitEnvironmentAsync();

        if (string.IsNullOrWhiteSpace(ProjectLocation))
        {
            ProjectLocation = _settingsService.Settings.LastProjectLocation
                              ?? Path.Combine(
                                  Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                                  "UnityProjects");
        }

        if (string.IsNullOrWhiteSpace(CompanyName))
        {
            CompanyName = _settingsService.Settings.LastCompanyName ?? string.Empty;
        }
    }

    [RelayCommand]
    private void MarkNamespaceEdited() => _namespaceManuallyEdited = true;

    [RelayCommand]
    private void MarkRepositoryNameEdited() => _repositoryNameManuallyEdited = true;

    [RelayCommand]
    private void BrowseLocation()
    {
        var selected = _fileDialogService.BrowseForFolder(ProjectLocation);
        if (!string.IsNullOrWhiteSpace(selected))
        {
            ProjectLocation = selected;
        }
    }

    [RelayCommand]
    private async Task RefreshGitEnvironmentAsync()
    {
        try
        {
            var git = await _gitService.DetectEnvironmentAsync();
            IsGitAvailable = git.IsInstalled;
            IsGitLfsAvailable = git.IsLfsInstalled;
            GitStatusMessage = git.IsInstalled
                ? $"{git.Version}" + (git.HasUserName ? $" · {git.UserName}" : " · user.name not set") +
                  (git.HasUserEmail ? string.Empty : " · user.email not set")
                : git.InstallGuidance;

            var gh = await _gitHubService.DetectEnvironmentAsync();
            IsGitHubCliAvailable = gh.IsCliInstalled;
            IsGitHubAuthenticated = gh.IsAuthenticated;
            AuthenticatedGitHubUser = gh.AuthenticatedUser;
            GitHubStatusMessage = !gh.IsCliInstalled
                ? gh.InstallGuidance
                : gh.IsAuthenticated
                    ? $"Signed in as {gh.AuthenticatedUser}"
                    : gh.AuthGuidance;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to detect Git/GitHub environment.");
            GitStatusMessage = "Unable to detect Git environment.";
            GitHubStatusMessage = "Unable to detect GitHub CLI environment.";
        }
    }

    [RelayCommand(CanExecute = nameof(CanSignInGitHub))]
    private async Task SignInGitHubAsync()
    {
        if (IsAuthenticating)
        {
            return;
        }

        CancelPendingSignIn();
        _signInCts = new CancellationTokenSource();
        var token = _signInCts.Token;

        IsAuthenticating = true;
        IsBusy = true;
        ValidationMessage = null;
        DeviceCode = null;
        VerificationUrl = null;
        AuthenticationInstruction =
            "Waiting for GitHub authentication. Your browser should open automatically. Enter the one-time code if prompted.";

        try
        {
            var progress = new Progress<string>(line =>
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    return;
                }

                try
                {
                    Logs.Add(line);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Unable to append GitHub auth log line.");
                }

                if (GitHubAuthOutputParser.TryParseDeviceCode(line, out var code) && !string.IsNullOrWhiteSpace(code))
                {
                    DeviceCode = code;
                }

                if (GitHubAuthOutputParser.TryParseVerificationUrl(line, out var url) && !string.IsNullOrWhiteSpace(url))
                {
                    VerificationUrl = url;
                }

                if (line.Contains("browser", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("one-time", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("Verification URL", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("Signed in", StringComparison.OrdinalIgnoreCase))
                {
                    GitHubStatusMessage = line;
                }
            });

            var result = await _gitHubService.LoginAsync(progress, token);
            DeviceCode = result.DeviceCode ?? DeviceCode;
            VerificationUrl = result.VerificationUrl ?? VerificationUrl;

            if (result.WasCancelled)
            {
                ValidationMessage = null;
                AuthenticationInstruction = "Sign-in cancelled. You can try again when ready.";
                GitHubStatusMessage = "GitHub sign-in cancelled.";
                return;
            }

            if (!result.Succeeded)
            {
                ValidationMessage = result.ErrorMessage
                                    ?? "GitHub sign-in did not complete. Install GitHub CLI and try again.";
                AuthenticationInstruction = BuildManualAuthInstruction(result);
                return;
            }

            AuthenticationInstruction = null;
            ValidationMessage = null;
            await RefreshGitEnvironmentAsync();
        }
        catch (OperationCanceledException)
        {
            ValidationMessage = null;
            AuthenticationInstruction = "Sign-in cancelled. You can try again when ready.";
            GitHubStatusMessage = "GitHub sign-in cancelled.";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "GitHub sign-in failed");
            ValidationMessage = ProcessLogRedactor.Redact(ex.Message);
            AuthenticationInstruction =
                "Sign-in failed. Install or repair GitHub CLI, then retry. If a verification URL is shown, open it manually.";
        }
        finally
        {
            IsAuthenticating = false;
            IsBusy = false;
            CancelPendingSignIn();
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancelSignIn))]
    private void CancelSignIn()
    {
        _signInCts?.Cancel();
        AuthenticationInstruction = "Cancelling GitHub sign-in…";
    }

    [RelayCommand]
    private async Task NextAsync()
    {
        ValidationMessage = null;
        if (!await ValidateCurrentStepAsync())
        {
            return;
        }

        CurrentStep++;
        if (CurrentStep == WizardStep.Template)
        {
            await LoadTemplatesAsync();
        }
        else if (CurrentStep == WizardStep.Structure)
        {
            RefreshFolderPreview();
        }
        else if (CurrentStep == WizardStep.GitHub)
        {
            await RefreshGitEnvironmentAsync();
            if (string.IsNullOrWhiteSpace(RepositoryName))
            {
                RepositoryName = RepositoryNameValidator.SuggestFromProjectName(ProjectName);
            }
        }
    }

    [RelayCommand]
    private void Back()
    {
        if (!CanGoBack)
        {
            return;
        }

        ValidationMessage = null;
        CurrentStep--;
    }

    [RelayCommand]
    private void CancelWizard()
    {
        if (IsCreating)
        {
            CancelCreation();
            return;
        }

        ResetWizardState();
        ExitRequested?.Invoke(this, EventArgs.Empty);
    }

    public void ResetWizard() => ResetWizardState();

    [RelayCommand]
    private void AddCustomFolder()
    {
        if (string.IsNullOrWhiteSpace(CustomFolderName))
        {
            return;
        }

        var relative = CustomFolderName.Replace('\\', '/').Trim('/');
        if (!relative.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
        {
            relative = $"Assets/_Project/{relative}";
        }

        if (Folders.Any(f => string.Equals(f.RelativePath, relative, StringComparison.OrdinalIgnoreCase)))
        {
            ValidationMessage = "That folder already exists in the structure.";
            return;
        }

        var option = new ProjectFolderOption
        {
            RelativePath = relative,
            DisplayName = Path.GetFileName(relative.Replace('/', Path.DirectorySeparatorChar)),
            IsEnabled = true,
            IsCustom = true
        };

        Folders.Add(new FolderOptionItemViewModel(option));
        CustomFolderName = string.Empty;
        ValidationMessage = null;
        RefreshFolderPreview();
    }

    [RelayCommand]
    private async Task CreateProjectAsync()
    {
        ValidationMessage = null;
        if (!await ValidateCurrentStepAsync())
        {
            return;
        }

        var configuration = BuildConfiguration();
        _settingsService.Settings.LastProjectLocation = configuration.ProjectLocation;
        _settingsService.Settings.LastCompanyName = configuration.CompanyName;
        _ = _settingsService.SaveAsync();

        CurrentStep = WizardStep.Progress;
        IsCreating = true;
        IsBusy = true;
        ErrorMessage = null;
        CanRetryGitHubSetup = false;
        Logs.Clear();
        ProgressMessage = "Starting…";
        ProgressStageLabel = "Unity project";
        CurrentStage = ProjectCreationStage.ValidatingConfiguration;
        GitHubStage = GitHubSetupStage.NotStarted;

        _creationCts = new CancellationTokenSource();
        var progress = new Progress<ProjectCreationProgress>(OnCreationProgress);

        try
        {
            var result = await _unityProjectService.CreateProjectAsync(
                configuration,
                progress,
                _creationCts.Token);

            if (!result.Succeeded || result.ProjectPath is null)
            {
                if (result.FinalStage != ProjectCreationStage.Cancelled)
                {
                    ErrorMessage = result.ErrorMessage ?? "Project creation failed.";
                    CurrentStage = ProjectCreationStage.Failed;
                }

                return;
            }

            CompletedProjectName = configuration.ProjectName;
            CompletedUnityVersion = configuration.UnityVersion;
            CompletedProjectPath = result.ProjectPath;
            CompletedEditorPath = configuration.UnityEditorPath;
            CompletedGitEnabled = configuration.Git.EnableGit;
            CompletedGitHubEnabled = configuration.Git.EnableGitHub;
            CompletedRepositoryUrl = null;
            CompletedSyncStatus = configuration.Git.EnableGit ? "LocalPending" : "Skipped";

            if (configuration.Git.EnableGit || configuration.Git.EnableGitHub)
            {
                ProgressStageLabel = "Git & GitHub";
                var gitProgress = new Progress<GitHubSetupProgress>(OnGitHubProgress);
                var gitResult = await _gitHubSetupService.SetupAsync(
                    result.ProjectPath,
                    configuration.Git,
                    gitProgress,
                    _creationCts.Token);

                CompletedRepositoryUrl = gitResult.RepositoryUrl;
                CompletedSyncStatus = gitResult.SyncStatus;
                CompletedGitEnabled = gitResult.LocalGitSucceeded || configuration.Git.EnableGit;
                CanRetryGitHubSetup = configuration.Git.EnableGitHub && !gitResult.GitHubSucceeded;

                await UpdateHistoryGitFieldsAsync(configuration, gitResult);

                if (!gitResult.Succeeded && gitResult.FinalStage != GitHubSetupStage.Cancelled)
                {
                    ErrorMessage = gitResult.ErrorMessage ?? "Git/GitHub setup failed.";
                    // Local Unity project is preserved; still show completion with retry.
                }
            }

            CurrentStep = WizardStep.Completed;
            NotifyCompletionProperties();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected project creation failure.");
            ErrorMessage = ex.Message;
            CurrentStage = ProjectCreationStage.Failed;
        }
        finally
        {
            IsCreating = false;
            IsBusy = false;
            _creationCts?.Dispose();
            _creationCts = null;
            NotifyStepProperties();
        }
    }

    [RelayCommand]
    private async Task RetryGitHubSetupAsync()
    {
        if (string.IsNullOrWhiteSpace(CompletedProjectPath))
        {
            return;
        }

        CurrentStep = WizardStep.Progress;
        IsCreating = true;
        IsBusy = true;
        ErrorMessage = null;
        ProgressStageLabel = "Git & GitHub retry";
        Logs.Clear();
        _creationCts = new CancellationTokenSource();

        try
        {
            var options = BuildGitOptions();
            options.ConfirmOverwriteRemote = true;
            var gitProgress = new Progress<GitHubSetupProgress>(OnGitHubProgress);
            var gitResult = await _gitHubSetupService.SetupAsync(
                CompletedProjectPath,
                options,
                gitProgress,
                _creationCts.Token);

            CompletedRepositoryUrl = gitResult.RepositoryUrl;
            CompletedSyncStatus = gitResult.SyncStatus;
            CanRetryGitHubSetup = options.EnableGitHub && !gitResult.GitHubSucceeded;

            var history = _projectHistoryService.Entries
                .FirstOrDefault(e => UnityPathRules.PathsEqual(e.ProjectPath, CompletedProjectPath));
            if (history is not null)
            {
                history.GitEnabled = gitResult.LocalGitSucceeded || options.EnableGit;
                history.GitHubEnabled = options.EnableGitHub;
                history.RepositoryUrl = gitResult.RepositoryUrl;
                history.RepositoryVisibility = options.Visibility.ToString();
                history.BranchName = gitResult.BranchName ?? options.DefaultBranch;
                history.LastSynchronizationStatus = gitResult.SyncStatus;
                await _projectHistoryService.UpdateAsync(history);
            }

            if (!gitResult.Succeeded && gitResult.FinalStage != GitHubSetupStage.Cancelled)
            {
                ErrorMessage = gitResult.ErrorMessage;
            }

            CurrentStep = WizardStep.Completed;
            NotifyCompletionProperties();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            CurrentStep = WizardStep.Completed;
        }
        finally
        {
            IsCreating = false;
            IsBusy = false;
            _creationCts?.Dispose();
            _creationCts = null;
            NotifyStepProperties();
        }
    }

    [RelayCommand]
    private void CancelCreation()
    {
        _creationCts?.Cancel();
        ProgressMessage = "Cancelling…";
    }

    [RelayCommand]
    private void OpenProjectFolder()
    {
        try
        {
            _externalApplicationService.OpenFolder(CompletedProjectPath);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void OpenWithUnity()
    {
        try
        {
            _externalApplicationService.OpenWithUnity(CompletedEditorPath, CompletedProjectPath);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void OpenWithRider()
    {
        try
        {
            _externalApplicationService.OpenWithRider(CompletedProjectPath);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void OpenWithCursor()
    {
        try
        {
            _externalApplicationService.OpenWithCursor(CompletedProjectPath);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void OpenGitHubRepository()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(CompletedRepositoryUrl))
            {
                _externalApplicationService.OpenUrl(CompletedRepositoryUrl);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void CreateAnother()
    {
        ResetWizardState();
        ExitRequested?.Invoke(this, EventArgs.Empty);
    }

    private async Task UpdateHistoryGitFieldsAsync(NewProjectConfiguration configuration, GitHubSetupResult gitResult)
    {
        var history = _projectHistoryService.Entries
            .FirstOrDefault(e => UnityPathRules.PathsEqual(e.ProjectPath, CompletedProjectPath));
        if (history is null)
        {
            return;
        }

        history.GitEnabled = gitResult.LocalGitSucceeded || configuration.Git.EnableGit;
        history.GitHubEnabled = configuration.Git.EnableGitHub;
        history.RepositoryUrl = gitResult.RepositoryUrl;
        history.RepositoryVisibility = configuration.Git.Visibility.ToString();
        history.BranchName = gitResult.BranchName ?? configuration.Git.DefaultBranch;
        history.LastSynchronizationStatus = gitResult.SyncStatus;
        await _projectHistoryService.UpdateAsync(history);
    }

    private void OnCreationProgress(ProjectCreationProgress progress)
    {
        CurrentStage = progress.Stage;
        ProgressMessage = progress.Message;
        AppendLog(progress.LogLine);
    }

    private void OnGitHubProgress(GitHubSetupProgress progress)
    {
        GitHubStage = progress.Stage;
        ProgressMessage = progress.Message;
        AppendLog(progress.LogLine);
    }

    private void AppendLog(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        Logs.Add(line);
        while (Logs.Count > 500)
        {
            Logs.RemoveAt(0);
        }
    }

    private async Task LoadEditorsAsync()
    {
        try
        {
            var editors = await _unityInstallationService.DetectInstalledEditorsAsync();
            var available = editors
                .Where(e => e.Availability == UnityAvailabilityStatus.Available)
                .ToArray();

            AvailableEditors.Clear();
            foreach (var editor in available)
            {
                var isDefault = UnityPathRules.PathsEqual(
                    editor.EditorPath,
                    _settingsService.Settings.DefaultUnityEditorPath);
                AvailableEditors.Add(new UnityInstallationItemViewModel(editor, isDefault));
            }

            SelectedEditor = AvailableEditors.FirstOrDefault(e => e.IsDefault)
                             ?? AvailableEditors.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load editors for wizard.");
            ValidationMessage = "Unable to load Unity Editors. Check the Editors page.";
        }
    }

    private async Task LoadTemplatesAsync()
    {
        Templates.Clear();
        SelectedTemplate = null;

        if (SelectedEditor is null)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var templates = await _unityProjectService.GetAvailableTemplatesAsync(SelectedEditor.EditorPath);
            foreach (var template in templates)
            {
                Templates.Add(template);
            }

            SelectedTemplate = Templates.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Template discovery failed.");
            ValidationMessage = "Unable to discover templates for the selected editor.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<bool> ValidateCurrentStepAsync()
    {
        switch (CurrentStep)
        {
            case WizardStep.ProjectInfo:
                if (!ProjectNameValidator.IsValid(ProjectName, out var nameError))
                {
                    ValidationMessage = nameError;
                    return false;
                }

                if (!NamespaceGenerator.IsValid(ProjectNamespace, out var nsError))
                {
                    ValidationMessage = nsError;
                    return false;
                }

                if (!ProjectPathValidator.IsValidLocation(ProjectLocation, out var locationError))
                {
                    ValidationMessage = locationError;
                    return false;
                }

                if (!ProjectPathValidator.CanCreateProjectAt(ProjectOutputPath, out var pathError))
                {
                    ValidationMessage = pathError;
                    return false;
                }

                if (SelectedEditor is null)
                {
                    ValidationMessage = "Select a Unity Editor version.";
                    return false;
                }

                return true;

            case WizardStep.Template:
                if (SelectedTemplate is null)
                {
                    ValidationMessage = "Select a Unity template.";
                    return false;
                }

                return true;

            case WizardStep.Structure:
                return true;

            case WizardStep.GitHub:
                if (EnableGit && !IsGitAvailable)
                {
                    ValidationMessage = GitStatusMessage ?? "Git is required when Git is enabled.";
                    return false;
                }

                if (EnableGitHub)
                {
                    if (!IsGitHubCliAvailable)
                    {
                        ValidationMessage = GitHubStatusMessage ?? "GitHub CLI is required.";
                        return false;
                    }

                    if (!IsGitHubAuthenticated)
                    {
                        ValidationMessage = "Sign in to GitHub before creating a remote repository.";
                        return false;
                    }

                    if (!RepositoryNameValidator.IsValid(RepositoryName, out var repoError))
                    {
                        ValidationMessage = repoError;
                        return false;
                    }

                    if (string.IsNullOrWhiteSpace(DefaultBranch))
                    {
                        ValidationMessage = "Default branch is required.";
                        return false;
                    }

                    if (EnableGitLfs && !IsGitLfsAvailable)
                    {
                        ValidationMessage = "Git LFS is not installed. Install it or disable the LFS option.";
                        return false;
                    }
                }

                return true;

            case WizardStep.Review:
                var validation = await _unityProjectService.ValidateProjectConfigurationAsync(BuildConfiguration());
                if (!validation.IsValid)
                {
                    ValidationMessage = string.Join(Environment.NewLine, validation.Issues.Select(i => i.Message));
                    return false;
                }

                return true;

            default:
                return true;
        }
    }

    private NewProjectConfiguration BuildConfiguration() =>
        new()
        {
            ProjectName = ProjectName.Trim(),
            CompanyName = CompanyName.Trim(),
            ProjectNamespace = ProjectNamespace.Trim(),
            ProjectLocation = Path.GetFullPath(ProjectLocation.Trim()),
            UnityEditorPath = SelectedEditor?.EditorPath ?? string.Empty,
            UnityVersion = SelectedEditor?.Version ?? string.Empty,
            Template = SelectedTemplate,
            Folders = Folders.Select(f => f.ToModel()).ToList(),
            CreateAssemblyDefinition = CreateAssemblyDefinition,
            CreateReadme = CreateReadme,
            CreateEditorConfig = CreateEditorConfig,
            Git = BuildGitOptions()
        };

    private GitSetupOptions BuildGitOptions() =>
        new()
        {
            EnableGit = EnableGit,
            EnableGitHub = EnableGitHub,
            RepositoryName = RepositoryName.Trim(),
            Description = RepositoryDescription.Trim(),
            Visibility = IsPrivateRepository ? GitHubVisibility.Private : GitHubVisibility.Public,
            DefaultBranch = string.IsNullOrWhiteSpace(DefaultBranch) ? "main" : DefaultBranch.Trim(),
            InitializeWithReadme = InitializeWithReadme,
            EnableGitLfs = EnableGitLfs,
            GitIgnorePreset = GitIgnorePreset
        };

    private void ResetWizardState()
    {
        _namespaceManuallyEdited = false;
        _repositoryNameManuallyEdited = false;
        CurrentStep = WizardStep.ProjectInfo;
        ProjectName = string.Empty;
        ProjectNamespace = string.Empty;
        CompanyName = _settingsService.Settings.LastCompanyName ?? string.Empty;
        ProjectLocation = _settingsService.Settings.LastProjectLocation
                          ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "UnityProjects");
        CustomFolderName = string.Empty;
        CreateAssemblyDefinition = true;
        CreateReadme = true;
        CreateEditorConfig = true;
        EnableGit = true;
        EnableGitHub = false;
        RepositoryName = string.Empty;
        RepositoryDescription = string.Empty;
        IsPrivateRepository = true;
        DefaultBranch = "main";
        InitializeWithReadme = false;
        EnableGitLfs = _settingsService.Settings.EnableGitLfsByDefault;
        GitIgnorePreset = _settingsService.Settings.PreferredGitIgnorePreset;
        ValidationMessage = null;
        ErrorMessage = null;
        Logs.Clear();
        ProgressMessage = string.Empty;
        ProgressStageLabel = string.Empty;
        CurrentStage = ProjectCreationStage.NotStarted;
        GitHubStage = GitHubSetupStage.NotStarted;
        IsBusy = false;
        IsCreating = false;
        CancelPendingSignIn();
        IsAuthenticating = false;
        AuthenticationInstruction = null;
        DeviceCode = null;
        VerificationUrl = null;
        CompletedProjectName = string.Empty;
        CompletedUnityVersion = string.Empty;
        CompletedProjectPath = string.Empty;
        CompletedEditorPath = string.Empty;
        CompletedRepositoryUrl = null;
        CompletedSyncStatus = null;
        CompletedGitEnabled = false;
        CompletedGitHubEnabled = false;
        CanRetryGitHubSetup = false;

        Folders.Clear();
        foreach (var folder in DefaultFolderStructure.CreateDefault())
        {
            var item = new FolderOptionItemViewModel(folder);
            item.PropertyChanged += (_, _) => RefreshFolderPreview();
            Folders.Add(item);
        }

        RefreshFolderPreview();
    }

    private void OnFoldersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (FolderOptionItemViewModel item in e.NewItems)
            {
                item.PropertyChanged += (_, _) => RefreshFolderPreview();
            }
        }

        RefreshFolderPreview();
    }

    private void RefreshFolderPreview()
    {
        FolderPreviewLines.Clear();
        foreach (var folder in Folders.Where(f => f.IsEnabled)
                     .OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase))
        {
            FolderPreviewLines.Add(folder.RelativePath.Replace('/', Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);
        }

        OnPropertyChanged(nameof(ReviewSummary));
    }

    private void NotifyCompletionProperties()
    {
        OnPropertyChanged(nameof(CanOpenFolder));
        OnPropertyChanged(nameof(CanOpenWithUnity));
        OnPropertyChanged(nameof(CanOpenWithRider));
        OnPropertyChanged(nameof(CanOpenWithCursor));
        OnPropertyChanged(nameof(CanOpenGitHubRepository));
    }

    private void NotifyStepProperties()
    {
        OnPropertyChanged(nameof(IsProjectInfoStep));
        OnPropertyChanged(nameof(IsTemplateStep));
        OnPropertyChanged(nameof(IsStructureStep));
        OnPropertyChanged(nameof(IsGitHubStep));
        OnPropertyChanged(nameof(IsReviewStep));
        OnPropertyChanged(nameof(IsProgressStep));
        OnPropertyChanged(nameof(IsCompletedStep));
        OnPropertyChanged(nameof(ShowWizardChrome));
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoNext));
        OnPropertyChanged(nameof(CanCreate));
        OnPropertyChanged(nameof(CanCancelCreation));
        OnPropertyChanged(nameof(StepTitle));
        OnPropertyChanged(nameof(ShowGitHubOptions));
        OnPropertyChanged(nameof(CanSignInGitHub));
    }

    private static string BuildManualAuthInstruction(GitHubLoginResult result)
    {
        if (!string.IsNullOrWhiteSpace(result.DeviceCode) && !string.IsNullOrWhiteSpace(result.VerificationUrl))
        {
            return $"Open {result.VerificationUrl} and enter code {result.DeviceCode}, then click Refresh.";
        }

        if (!string.IsNullOrWhiteSpace(result.VerificationUrl))
        {
            return $"Open {result.VerificationUrl} in your browser to continue, then click Refresh.";
        }

        return "Complete authentication in your browser if it opened, then click Refresh. You can also retry Sign in with GitHub.";
    }

    private void CancelPendingSignIn()
    {
        if (_signInCts is null)
        {
            return;
        }

        _signInCts.Cancel();
        _signInCts.Dispose();
        _signInCts = null;
    }
}
