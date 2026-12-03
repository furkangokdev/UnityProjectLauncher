namespace UnityProjectLauncher.Core.Models;

public sealed class ValidationIssue
{
    public required string Message { get; init; }

    public string? FieldName { get; init; }
}

public sealed class ConfigurationValidationResult
{
    public bool IsValid => Issues.Count == 0;

    public List<ValidationIssue> Issues { get; init; } = [];

    public static ConfigurationValidationResult Success() => new();

    public static ConfigurationValidationResult Failure(params ValidationIssue[] issues) =>
        new() { Issues = issues.ToList() };
}
