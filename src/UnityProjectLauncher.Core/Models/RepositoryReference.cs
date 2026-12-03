namespace UnityProjectLauncher.Core.Models;

public sealed class RepositoryReference
{
    public required string Owner { get; init; }

    public required string Name { get; init; }

    public string FullName => $"{Owner}/{Name}";

    public string HttpsUrl => $"https://github.com/{Owner}/{Name}";

    public string? OriginalInput { get; init; }
}
