using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.State;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.Standalone;

/// <summary>
/// Keeps today's prayer day without Home Assistant: Aladhan's times for the fixed place or the PC's location,
/// fetched once per day and place (again after moving <see cref="RefetchKm"/> km or changing the method), and
/// kept in the preferences for offline starts.
/// </summary>
public sealed class StandaloneDayService
{
    public const double RefetchKm = 5;
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(1);

    private readonly IAladhanClient _aladhan;
    private readonly LocationTracker _location;
    private readonly IPreferencesStore _preferences;
    private readonly LocalCalendar _calendar;
    private readonly ILog _log;

    private (DateOnly Date, Coordinate Place, int Method)? _fetchedFor;
    private DateTimeOffset? _lastFailure;
    private bool _busy;

    public StandaloneDayService(IAladhanClient aladhan, LocationTracker location, IPreferencesStore preferences,
        LocalCalendar calendar, DateTimeOffset now, ILog? log = null)
    {
        _log = log ?? NullLog.Instance;
        _aladhan = aladhan;
        _location = location;
        _preferences = preferences;
        _calendar = calendar;
        // Yesterday's times would count down to the wrong moments; only today's are worth showing offline.
        var saved = preferences.LastStandaloneDay;
        Day = saved?.TimeOf(Prayer.Fajr) is { } fajr && calendar.DateOf(fajr) == calendar.DateOf(now) ? saved : PrayerDay.Empty;
        Status = Day.IsComplete ? StandaloneStatus.Ready : StandaloneStatus.Waiting;
        _log.Info(Day.IsComplete ? "standalone: today's saved times loaded" : "standalone: no saved times for today");
    }

    public PrayerDay Day { get; private set; }

    public StandaloneStatus Status { get; private set; }

    /// <summary>Forgets what was fetched, so the next refresh asks Aladhan again.</summary>
    public void Forget()
    {
        _fetchedFor = null;
        _lastFailure = null;
    }

    /// <summary>Fetches when needed. Safe to call often; it returns at once while a fetch is running.</summary>
    public async Task RefreshAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        try
        {
            var settings = _preferences.Standalone;
            var place = settings.ManualPlace?.Coordinate ?? await _location.CurrentAsync(now, cancellationToken).ConfigureAwait(true);
            if (place is not { } at)
            {
                if (!Day.IsComplete)
                {
                    Status = _location.Status == LocationStatus.Denied ? StandaloneStatus.LocationDenied : StandaloneStatus.NoLocation;
                }
                return;
            }

            var today = _calendar.DateOf(now);
            if (_fetchedFor is { } done && done.Date == today && done.Method == settings.Method && done.Place.DistanceKm(at) < RefetchKm)
            {
                return;
            }
            if (_lastFailure is { } failed && now - failed < RetryAfter)
            {
                return;
            }

            try
            {
                var day = await _aladhan.DayAsync(today, at.Rounded, settings.Method, cancellationToken).ConfigureAwait(true);
                _fetchedFor = (today, at, settings.Method);
                _lastFailure = null;
                Day = day;
                Status = StandaloneStatus.Ready;
                _preferences.LastStandaloneDay = day;
                _log.Info($"standalone: times fetched for {today:yyyy-MM-dd}, method {settings.Method}");
            }
            catch (PrayerTimesUnavailableException e)
            {
                _lastFailure = now;
                _log.Info($"standalone: fetch failed: {e.Message} {e.InnerException?.Message}");
                if (!Day.IsComplete || _calendar.DateOf(Day.TimeOf(Prayer.Fajr)!.Value) != today)
                {
                    Status = StandaloneStatus.Unavailable;
                }
            }
        }
        finally
        {
            _busy = false;
        }
    }
}
