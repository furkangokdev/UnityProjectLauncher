using System.IO;
using Microsoft.Win32;

namespace UnityProjectLauncher.App.Services;

public sealed class WpfFileDialogService : IFileDialogService
{
    public string? BrowseForUnityEditor()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Unity Editor executable",
            Filter = "Unity Editor|Unity.exe|Executable files (*.exe)|*.exe|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? BrowseForFolder(string? initialPath = null)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select project location",
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(initialPath) && Directory.Exists(initialPath))
        {
            dialog.InitialDirectory = initialPath;
        }

        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }
}
