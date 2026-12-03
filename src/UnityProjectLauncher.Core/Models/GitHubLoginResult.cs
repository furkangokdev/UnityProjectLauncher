namespace UnityProjectLauncher.Core.Models;

public sealed class GitHubLoginResult
{
    public bool Succeeded { get; init; }

    public string? AuthenticatedUser { get; init; }

    public string? ErrorMessage { get; init; }

    public string? DeviceCode { get; init; }

    public string? VerificationUrl { get; init; }

    public bool WasCancelled { get; init; }

    public bool BrowserLaunchAttempted { get; init; }

    public bool BrowserLaunchSucceeded { get; init; }

    public static GitHubLoginResult Cancelled() => new()
    {
        Succeeded = false,
        WasCancelled = true,
        ErrorMessage = "GitHub sign-in was cancelled."
    };

    public static GitHubLoginResult Failed(string errorMessage, string? deviceCode = null, string? verificationUrl = null) =>
        new()
        {
            Succeeded = false,
            ErrorMessage = errorMessage,
            DeviceCode = deviceCode,
            VerificationUrl = verificationUrl
        };

    public static GitHubLoginResult Success(string user, string? deviceCode = null, string? verificationUrl = null) =>
        new()
        {
            Succeeded = true,
            AuthenticatedUser = user,
            DeviceCode = deviceCode,
            VerificationUrl = verificationUrl
        };
}
