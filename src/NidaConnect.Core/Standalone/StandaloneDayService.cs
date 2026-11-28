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
    public static readonly TimeSpan LocationEvery = TimeSpan.FromMinutes(10);

    private readonly IAladhanClient _aladhan;
    private readonly ILocationProvider _location;
    private readonly IPreferencesStore _preferences;
    private readonly LocalCalendar _calendar;
    private readonly ILog _log;

    private (DateOnly Date, Coordinate Place, int Method)? _fetchedFor;
    private DateTimeOffset? _lastFailure;
    private DateTimeOffset? _nextLocationCheck;
    private Coordinate? _here;
    private bool _busy;
    private LocationStatus _locationStatus = LocationStatus.Unknown;

    public StandaloneDayService(IAladhanClient aladhan, ILocationProvider location, IPreferencesStore preferences,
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
            var place = settings.ManualPlace?.Coordinate ?? await HereAsync(now, cancellationToken).ConfigureAwait(true);
            if (place is not { } at)
            {
                if (!Day.IsComplete)
                {
                    Status = _locationStatus == LocationStatus.Denied ? StandaloneStatus.LocationDenied : StandaloneStatus.NoLocation;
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

    /// <summary>
    /// The PC's location, asked at most every <see cref="LocationEvery"/>, or after <see cref="RetryAfter"/>
    /// while Windows has not given one; the last known one in between.
    /// </summary>
    private async Task<Coordinate?> HereAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (_nextLocationCheck is { } next && now < next)
        {
            return _here;
        }
        var fix = await _location.CurrentAsync(cancellationToken).ConfigureAwait(true);
        _nextLocationCheck = now + (fix.Place is null ? RetryAfter : LocationEvery);
        if (fix.Status != _locationStatus || fix.Place is null)
        {
            _log.Info($"location: {fix.Status}, {(fix.Place is null ? "no position" : "position known")}");
        }
        _locationStatus = fix.Status;
        if (fix.Place is { } place)
        {
            _here = place;
        }
        return _here;
    }
}
