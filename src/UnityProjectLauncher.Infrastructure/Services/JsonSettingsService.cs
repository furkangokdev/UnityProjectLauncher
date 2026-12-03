using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;

namespace UnityProjectLauncher.Infrastructure.Services;

public sealed class JsonSettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly ILogger<JsonSettingsService> _logger;
    private readonly string _settingsFilePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    [ActivatorUtilitiesConstructor]
    public JsonSettingsService(ILogger<JsonSettingsService> logger)
        : this(logger, GetDefaultSettingsPath())
    {
    }

    public JsonSettingsService(ILogger<JsonSettingsService> logger, string settingsFilePath)
    {
        _logger = logger;
        _settingsFilePath = settingsFilePath;
        Settings = new AppSettings();
    }

    public AppSettings Settings { get; private set; }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                _logger.LogInformation("Settings file not found at {Path}. Using defaults.", _settingsFilePath);
                Settings = new AppSettings();
                return;
            }

            await using var stream = File.OpenRead(_settingsFilePath);
            var loaded = await JsonSerializer
                .DeserializeAsync<AppSettings>(stream, SerializerOptions, cancellationToken)
                .ConfigureAwait(false);

            Settings = loaded ?? new AppSettings();
            _logger.LogInformation("Settings loaded from {Path}.", _settingsFilePath);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Failed to load settings from {Path}. Using defaults.", _settingsFilePath);
            Settings = new AppSettings();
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
            var directory = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await using var stream = File.Create(_settingsFilePath);
            await JsonSerializer
                .SerializeAsync(stream, Settings, SerializerOptions, cancellationToken)
                .ConfigureAwait(false);

            _logger.LogInformation("Settings saved to {Path}.", _settingsFilePath);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static string GetDefaultSettingsPath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "UnityProjectLauncher", "settings.json");
    }
}
