namespace UnityProjectLauncher.App.Services;

public interface IExternalApplicationService
{
    bool CanOpenFolder { get; }

    bool CanOpenWithUnity { get; }

    bool CanOpenWithRider { get; }

    bool CanOpenWithCursor { get; }

    void OpenFolder(string path);

    void OpenWithUnity(string unityEditorPath, string projectPath);

    void OpenWithRider(string projectPath);

    void OpenWithCursor(string projectPath);

    void OpenUrl(string url);
}
