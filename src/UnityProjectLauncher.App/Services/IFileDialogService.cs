namespace UnityProjectLauncher.App.Services;

public interface IFileDialogService
{
    string? BrowseForUnityEditor();

    string? BrowseForFolder(string? initialPath = null);
}
