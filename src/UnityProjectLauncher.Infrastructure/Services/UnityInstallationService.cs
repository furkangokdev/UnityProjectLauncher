using Microsoft.Extensions.Logging;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Core.Models;
using UnityProjectLauncher.Core.Unity;
using UnityProjectLauncher.Infrastructure.Unity;

namespace UnityProjectLauncher.Infrastructure.Services;

public sealed class UnityInstallationService : IUnityInstallationService
{
    private readonly UnityHubDiscovery _hubDiscovery;
    private readonly UnityCommonPathDiscovery _commonPathDiscovery;
    private readonly UnityEditorValidator _validator;
    private readonly ISettingsService _settingsService;
    private readonly ILogger<UnityInstallationService> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private IReadOnlyList<UnityInstallation> _cachedInstallations = [];

    public UnityInstallationService(
        UnityHubDiscovery hubDiscovery,
        UnityCommonPathDiscovery commonPathDiscovery,
        UnityEditorValidator validator,
        ISettingsService settingsService,
        ILogger<UnityInstallationService> logger)
    {
        _hubDiscovery = hubDiscovery;
        _commonPathDiscovery = commonPathDiscovery;
        _validator = validator;
        _settingsService = settingsService;
        _logger = logger;
    }

    public async Task<IReadOnlyList<UnityInstallation>> DetectInstalledEditorsAsync(
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var installations = new List<UnityInstallation>();

            var hubCandidates = await _hubDiscovery.DiscoverAsync(cancellationToken).ConfigureAwait(false);
            AddCandidates(installations, hubCandidates);

            AddCandidates(installations, _commonPathDiscovery.Discover());

            foreach (var manualPath in _settingsService.Settings.ManualUnityEditorPaths.ToArray())
            {
                var installation = _validator.TryCreateInstallation(
                    manualPath,
                    UnityDetectionSource.Manual);

                if (installation is null)
                {
                    _logger.LogWarning("Manual Unity path is no longer valid: {Path}", manualPath);
                    continue;
                }

                AddUnique(installations, installation);
            }

            _cachedInstallations = installations
                .OrderByDescending(i => i.Version, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.InstallationPath, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            _logger.LogInformation("Detected {Count} Unity editor installation(s).", _cachedInstallations.Count);
            return _cachedInstallations;
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<UnityEditorValidationResult> ValidateEditorAsync(
        string path,
        CancellationToken cancellationToken = default) =>
        _validator.ValidateAsync(path, cancellationToken);

    public async Task<IReadOnlyList<string>> GetEditorVersionsAsync(
        CancellationToken cancellationToken = default)
    {
        var installations = _cachedInstallations.Count > 0
            ? _cachedInstallations
            : await DetectInstalledEditorsAsync(cancellationToken).ConfigureAwait(false);

        return installations
            .Select(i => i.Version)
            .Where(v => !string.IsNullOrWhiteSpace(v) &&
                        !string.Equals(v, "Unknown", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(v => v, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<UnityInstallation> AddManualInstallationAsync(
        string path,
        CancellationToken cancellationToken = default)
    {
        var validation = await ValidateEditorAsync(path, cancellationToken).ConfigureAwait(false);
        if (!validation.IsValid ||
            validation.EditorPath is null ||
            validation.InstallationPath is null ||
            validation.Version is null)
        {
            throw new InvalidOperationException(
                validation.ErrorMessage ?? "The selected path is not a valid Unity Editor.");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var existing = _cachedInstallations.FirstOrDefault(i =>
                UnityPathRules.PathsEqual(i.EditorPath, validation.EditorPath));

            if (existing is not null)
            {
                return existing;
            }

            var installation = new UnityInstallation
            {
                Version = validation.Version,
                EditorPath = validation.EditorPath,
                InstallationPath = validation.InstallationPath,
                Architecture = validation.Architecture,
                Availability = UnityAvailabilityStatus.Available,
                DetectionSource = UnityDetectionSource.Manual
            };

            if (!_settingsService.Settings.ManualUnityEditorPaths.Any(p =>
                    UnityPathRules.PathsEqual(p, installation.EditorPath)))
            {
                _settingsService.Settings.ManualUnityEditorPaths.Add(installation.EditorPath);
                await _settingsService.SaveAsync(cancellationToken).ConfigureAwait(false);
            }

            var merged = _cachedInstallations.ToList();
            merged.Add(installation);
            _cachedInstallations = merged
                .OrderByDescending(i => i.Version, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.InstallationPath, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return installation;
        }
        finally
        {
            _gate.Release();
        }
    }

    private void AddCandidates(
        ICollection<UnityInstallation> installations,
        IEnumerable<DiscoveredEditorCandidate> candidates)
    {
        foreach (var candidate in candidates)
        {
            var installation = _validator.TryCreateInstallation(
                candidate.Path,
                candidate.Source,
                candidate.Version);

            if (installation is null)
            {
                continue;
            }

            AddUnique(installations, installation);
        }
    }

    private static void AddUnique(ICollection<UnityInstallation> installations, UnityInstallation installation)
    {
        var duplicate = installations.FirstOrDefault(existing =>
            UnityPathRules.PathsEqual(existing.EditorPath, installation.EditorPath) ||
            UnityPathRules.PathsEqual(existing.InstallationPath, installation.InstallationPath));

        if (duplicate is null)
        {
            installations.Add(installation);
            return;
        }

        // Prefer Available over Incomplete/Unavailable, and Hub metadata over weaker sources when equal.
        if (GetRank(installation) > GetRank(duplicate))
        {
            installations.Remove(duplicate);
            installations.Add(installation);
        }
    }

    private static int GetRank(UnityInstallation installation)
    {
        var availabilityScore = installation.Availability switch
        {
            UnityAvailabilityStatus.Available => 30,
            UnityAvailabilityStatus.Incomplete => 20,
            _ => 10
        };

        var sourceScore = installation.DetectionSource switch
        {
            UnityDetectionSource.Manual => 4,
            UnityDetectionSource.UnityHub => 3,
            UnityDetectionSource.UnityHubMetadata => 2,
            _ => 1
        };

        return availabilityScore + sourceScore;
    }
}
