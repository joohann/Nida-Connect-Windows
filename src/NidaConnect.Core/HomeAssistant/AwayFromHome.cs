using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.HomeAssistant;

/// <summary>Where the PC is while it is away from Nida's location. Value object.</summary>
public sealed record AwayPlace(double DistanceKm);

/// <summary>
/// Away from home, the prayer times follow where the PC is: beyond <c>away.distanceKm</c> from Nida's location
/// (or Home Assistant's home when Nida follows it), Aladhan's times for the current place, calculated with Nida's
/// method. Fetched once per day and place, again after moving 5 km. Pre-adhan, sounds and volumes stay Nida's.
/// </summary>
public sealed class AwayFromHome(IAladhanClient aladhan, LocationTracker location, HomeAssistantConnection homeAssistant,
    double distanceKm, LocalCalendar calendar, ILog log)
{
    private (DateOnly Date, Coordinate Place, int Method)? _fetchedFor;
    private DateTimeOffset? _lastFailure;
    private bool _busy;

    /// <summary>Set while the PC is further than the distance from home; null at home or when unknown.</summary>
    public AwayPlace? Away { get; private set; }

    /// <summary>Today's times for where the PC is; empty at home or before they arrive.</summary>
    public PrayerDay Day { get; private set; } = PrayerDay.Empty;

    public async Task RefreshAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        try
        {
            var here = await location.CurrentAsync(now, cancellationToken).ConfigureAwait(true);
            if (homeAssistant.Home is not { } home || here is not { } at || at.DistanceKm(home) <= distanceKm)
            {
                AtHome();
                return;
            }
            var distance = at.DistanceKm(home);
            if (Away is null)
            {
                log.Info($"away: {Math.Round(distance)} km from home, using times for this place");
            }
            Away = new AwayPlace(distance);

            var today = calendar.DateOf(now);
            var method = homeAssistant.Method;
            if (_fetchedFor is { } done && done.Date == today && done.Method == method
                && done.Place.DistanceKm(at) < StandaloneDayService.RefetchKm)
            {
                return;
            }
            if (_lastFailure is { } failed && now - failed < StandaloneDayService.RetryAfter)
            {
                return;
            }
            try
            {
                Day = await aladhan.DayAsync(today, at.Rounded, method, cancellationToken).ConfigureAwait(true);
                _fetchedFor = (today, at, method);
                _lastFailure = null;
                log.Info($"away: times fetched for {today:yyyy-MM-dd}, method {method}");
            }
            catch (PrayerTimesUnavailableException e)
            {
                _lastFailure = now;
                log.Info($"away: fetch failed: {e.Message}");
            }
        }
        finally
        {
            _busy = false;
        }
    }

    private void AtHome()
    {
        if (Away is not null)
        {
            log.Info("away: back home, using Nida's times");
        }
        Away = null;
        Day = PrayerDay.Empty;
        _fetchedFor = null;
    }
}
