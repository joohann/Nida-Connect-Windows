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
    AwayFromHome away,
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

    /// <summary>
    /// With Home Assistant: the times for where the PC is when it is away from home, otherwise Nida's. Aladhan's own
    /// times fill in until Nida answers.
    /// </summary>
    public PrayerDay Day => !UsesHomeAssistant ? standalone.Day
        : away.Away is not null && away.Day.IsComplete ? away.Day
        : !homeAssistant.Day.Times.IsEmpty ? homeAssistant.Day
        : standalone.Day;

    /// <summary>Set while the PC is away from home and uses times for where it is.</summary>
    public AwayPlace? Away => UsesHomeAssistant ? away.Away : null;

    public PreAdhanSettings PreAdhan => UsesHomeAssistant ? homeAssistant.PreAdhan : preferences.Standalone.PreAdhan;

    public AppSettings Settings => preferences.Settings;

    public StandaloneStatus Status => standalone.Status;

    public ConnectionState Connection => homeAssistant.State;

    /// <summary>How the Home Assistant connection runs: home, external or Nabu Casa; null when not connected.</summary>
    public Sounds.RouteKind? Route => UsesHomeAssistant ? homeAssistant.RouteKind : null;

    /// <summary>
    /// The refresh button: with Home Assistant, re-reads Nida's settings, or reconnects when the connection is down;
    /// without it, fetches today's times again.
    /// </summary>
    public void Refresh(DateTimeOffset now)
    {
        if (UsesHomeAssistant)
        {
            homeAssistant.Refresh();
            _ = Guard(() => away.RefreshAsync(now));
        }
        else
        {
            standalone.Forget();
            _ = RefreshAsync(now);
        }
    }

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
        // Aladhan only fills in while Nida has no times; away from home it gives the times for where the PC is.
        if (!UsesHomeAssistant || homeAssistant.Day.Times.IsEmpty)
        {
            _ = RefreshAsync(now);
        }
        if (UsesHomeAssistant)
        {
            _ = Guard(() => away.RefreshAsync(now));
        }
    }

    /// <summary>The outer edge of the background work: anything unexpected is logged instead of lost.</summary>
    private Task RefreshAsync(DateTimeOffset now) => Guard(() => standalone.RefreshAsync(now));

    private async Task Guard(Func<Task> work)
    {
        try
        {
            await work().ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Top-level boundary of fire-and-forget work: log every failure.
        catch (Exception e)
#pragma warning restore CA1031
        {
            log.Info($"refresh failed: {e.GetType().Name}: {e.Message}");
        }
    }
}
