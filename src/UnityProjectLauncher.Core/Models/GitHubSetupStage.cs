namespace UnityProjectLauncher.Core.Models;

public enum GitHubSetupStage
{
    NotStarted,
    CheckingGit,
    CheckingGitHubCli,
    VerifyingAuthentication,
    ConfiguringGit,
    InitializingRepository,
    CreatingInitialCommit,
    CreatingGitHubRepository,
    ConnectingRemote,
    PushingProject,
    VerifyingRemote,
    Completed,
    Failed,
    Cancelled
}
