namespace UnityProjectLauncher.Core.Models;

public enum ProjectCreationStage
{
    NotStarted,
    ValidatingConfiguration,
    CreatingUnityProject,
    GeneratingFolderStructure,
    GeneratingConfigurationFiles,
    SavingProjectInformation,
    Completed,
    Failed,
    Cancelled
}
