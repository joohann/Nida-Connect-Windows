using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.State;

/// <summary>
/// Combines the prayer source, the clock and the settings into what the UI reads.
/// Only the source without Home Assistant exists yet; the Home Assistant source joins it here later.
/// </summary>
public sealed class PrayerCoordinator(IPreferencesStore preferences, StandaloneDayService standalone, ILog log) : IPrayerState, ISecondListener
{
    /// <summary>How often the times are checked; a fetch only happens when the day or place changed.</summary>
    public static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(30);

    private DateTimeOffset? _lastCheck;

    public PrayerDay Day => standalone.Day;

    public PreAdhanSettings PreAdhan => preferences.Standalone.PreAdhan;

    public AppSettings Settings => preferences.Settings;

    public StandaloneStatus Status => standalone.Status;

    public void OnSecond(DateTimeOffset now)
    {
        if (_lastCheck is { } last && now - last < CheckEvery)
        {
            return;
        }
        _lastCheck = now;
        _ = RefreshAsync(now);
    }

    /// <summary>The outer edge of the background work: anything unexpected is logged instead of lost.</summary>
    private async Task RefreshAsync(DateTimeOffset now)
    {
        try
        {
            await standalone.RefreshAsync(now).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Top-level boundary of fire-and-forget work: log every failure.
        catch (Exception e)
#pragma warning restore CA1031
        {
            log.Info($"refresh failed: {e.GetType().Name}: {e.Message}");
        }
    }
}
