using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Unity;

namespace UnityProjectLauncher.Infrastructure.Services;

public sealed class ProjectHistoryService : IProjectHistoryService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly ILogger<ProjectHistoryService> _logger;
    private readonly string _historyFilePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private List<ProjectHistoryEntry> _entries = [];

    [ActivatorUtilitiesConstructor]
    public ProjectHistoryService(ILogger<ProjectHistoryService> logger)
        : this(logger, GetDefaultHistoryPath())
    {
    }

    public ProjectHistoryService(ILogger<ProjectHistoryService> logger, string historyFilePath)
    {
        _logger = logger;
        _historyFilePath = historyFilePath;
    }

    public IReadOnlyList<ProjectHistoryEntry> Entries => _entries;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_historyFilePath))
            {
                _entries = [];
                return;
            }

            await using var stream = File.OpenRead(_historyFilePath);
            var loaded = await JsonSerializer
                .DeserializeAsync<List<ProjectHistoryEntry>>(stream, SerializerOptions, cancellationToken)
                .ConfigureAwait(false);

            _entries = loaded ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Failed to load project history from {Path}", _historyFilePath);
            _entries = [];
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task AddAsync(ProjectHistoryEntry entry, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _entries.RemoveAll(existing =>
                UnityPathRules.PathsEqual(existing.ProjectPath, entry.ProjectPath));
            _entries.Insert(0, entry);
            await SaveCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpdateAsync(ProjectHistoryEntry entry, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var index = _entries.FindIndex(existing =>
                UnityPathRules.PathsEqual(existing.ProjectPath, entry.ProjectPath));
            if (index >= 0)
            {
                _entries[index] = entry;
            }
            else
            {
                _entries.Insert(0, entry);
            }

            await SaveCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await SaveCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveCoreAsync(CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_historyFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var stream = File.Create(_historyFilePath);
        await JsonSerializer
            .SerializeAsync(stream, _entries, SerializerOptions, cancellationToken)
            .ConfigureAwait(false);
    }

    private static string GetDefaultHistoryPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "UnityProjectLauncher", "project-history.json");
    }
}
