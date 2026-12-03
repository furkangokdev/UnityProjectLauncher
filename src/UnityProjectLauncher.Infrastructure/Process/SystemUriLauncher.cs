using System.Diagnostics;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;

namespace UnityProjectLauncher.Infrastructure.Process;

public sealed class SystemUriLauncher : IUriLauncher
{
    private readonly ILogger<SystemUriLauncher> _logger;

    public SystemUriLauncher(ILogger<SystemUriLauncher> logger)
    {
        _logger = logger;
    }

    public bool TryOpen(string uri, out string? errorMessage)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            errorMessage = "Verification URL was empty.";
            return false;
        }

        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed)
            || (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
        {
            errorMessage = "Verification URL was invalid.";
            return false;
        }

        try
        {
            // UseShellExecute = true lets Windows open the user's default browser.
            // Do not hardcode a browser executable path.
            var started = System.Diagnostics.Process.Start(new ProcessStartInfo
            {
                FileName = parsed.AbsoluteUri,
                UseShellExecute = true
            });

            if (started is null)
            {
                errorMessage = "The operating system did not start a browser process.";
                _logger.LogWarning("Default browser launch returned null for a verification URL.");
                return false;
            }

            errorMessage = null;
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = "Unable to open the default browser. Open the verification URL manually.";
            _logger.LogWarning(ex, "Failed to open verification URL in the default browser.");
            return false;
        }
    }
}
