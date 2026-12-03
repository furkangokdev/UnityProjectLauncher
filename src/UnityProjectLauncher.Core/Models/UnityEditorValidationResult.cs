namespace UnityProjectLauncher.Core.Models;

public sealed class UnityEditorValidationResult
{
    public required bool IsValid { get; init; }

    public string? Version { get; init; }

    public string? EditorPath { get; init; }

    public string? InstallationPath { get; init; }

    public UnityArchitecture Architecture { get; init; } = UnityArchitecture.Unknown;

    public string? ErrorMessage { get; init; }

    public static UnityEditorValidationResult Success(
        string version,
        string editorPath,
        string installationPath,
        UnityArchitecture architecture) =>
        new()
        {
            IsValid = true,
            Version = version,
            EditorPath = editorPath,
            InstallationPath = installationPath,
            Architecture = architecture
        };

    public static UnityEditorValidationResult Failure(string errorMessage) =>
        new()
        {
            IsValid = false,
            ErrorMessage = errorMessage
        };
}
