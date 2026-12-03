namespace UnityProjectLauncher.Core.Models;

public enum GitHubWorkflowStage
{
    NotStarted = 0,
    CheckingGitHubCli,
    VerifyingAuthentication,
    PreparingDestination,
    CreatingRepositoryFromTemplate,
    CloningRepository,
    DetectingProject,
    MatchingUnityEditor,
    SavingHistory,
    Completed,
    Failed,
    Cancelled
}
