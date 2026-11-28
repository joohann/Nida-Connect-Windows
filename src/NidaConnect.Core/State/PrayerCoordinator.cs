using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.State;

/// <summary>
/// Combines the prayer sources, the clock and the settings into what the UI reads. With Home Assistant signed in,
/// the times and pre-adhan settings are Nida's; otherwise, or until Nida answers, they come from Aladhan.
/// </summary>
public sealed class PrayerCoordinator(
    IPreferencesStore preferences,
    StandaloneDayService standalone,
    HomeAssistantConnection homeAssistant,
    ILog log) : IPrayerState, ISecondListener
{
    /// <summary>How often the times are checked; a fetch only happens when the day or place changed.</summary>
    public static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(30);

    /// <summary>Nida's settings change without a state event; re-read them this often.</summary>
    public static readonly TimeSpan SettingsEvery = TimeSpan.FromMinutes(10);

    private DateTimeOffset? _lastCheck;
    private DateTimeOffset? _lastSettings;

    /// <summary>True when the times come from Nida in Home Assistant.</summary>
    public bool UsesHomeAssistant => homeAssistant.IsConfigured && preferences.Settings.Source == PrayerSource.HomeAssistant;

    public PrayerDay Day => UsesHomeAssistant && !homeAssistant.Day.Times.IsEmpty ? homeAssistant.Day : standalone.Day;

    public PreAdhanSettings PreAdhan => UsesHomeAssistant ? homeAssistant.PreAdhan : preferences.Standalone.PreAdhan;

    public AppSettings Settings => preferences.Settings;

    public StandaloneStatus Status => standalone.Status;

    public ConnectionState Connection => homeAssistant.State;

    public void OnSecond(DateTimeOffset now)
    {
        if (UsesHomeAssistant && (_lastSettings is not { } settingsAt || now - settingsAt >= SettingsEvery))
        {
            if (_lastSettings is not null)
            {
                homeAssistant.RefreshSettings();
            }
            _lastSettings = now;
        }
        if (_lastCheck is { } last && now - last < CheckEvery)
        {
            return;
        }
        _lastCheck = now;
        // Aladhan only fills in while Nida has no times, so the location is not asked for without need.
        if (!UsesHomeAssistant || homeAssistant.Day.Times.IsEmpty)
        {
            _ = RefreshAsync(now);
        }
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
