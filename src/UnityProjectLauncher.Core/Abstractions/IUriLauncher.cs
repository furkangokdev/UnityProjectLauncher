namespace UnityProjectLauncher.Core.Abstractions;

public interface IUriLauncher
{
    /// <summary>
    /// Opens a URI with the operating system's default handler (e.g. default browser for https).
    /// </summary>
    /// <returns>True when the OS accepted the launch request; false on failure.</returns>
    bool TryOpen(string uri, out string? errorMessage);
}
