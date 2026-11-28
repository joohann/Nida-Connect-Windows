using NidaConnect.Core.Domain;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;

namespace NidaConnect.Core.Tests;

public class StandaloneDayServiceTests
{
    private static readonly Coordinate Amsterdam = new(52.37, 4.90);

    private readonly FakeAladhan _aladhan = new();
    private readonly FakeLocation _location = new() { Fix = new LocationFix(Amsterdam, LocationStatus.Allowed) };
    private readonly MemoryPreferences _preferences = new();

    private StandaloneDayService Service(DateTimeOffset? now = null) =>
        new(_aladhan, _location, _preferences, T.Calendar, now ?? T.At(9, 0));

    [Fact]
    public async Task Fetches_once_per_day_and_keeps_the_day_for_offline_starts()
    {
        var service = Service();

        await service.RefreshAsync(T.At(9, 0));
        await service.RefreshAsync(T.At(9, 1));

        Assert.Equal(1, _aladhan.Calls);
        Assert.Equal(StandaloneStatus.Ready, service.Status);
        Assert.Equal(T.Day(), service.Day);
        Assert.Equal(T.Day(), _preferences.LastStandaloneDay);
        Assert.Equal(new Coordinate(52.37, 4.9), _aladhan.LastPlace);
    }

    [Fact]
    public async Task Fetches_again_on_a_new_day()
    {
        var service = Service();
        await service.RefreshAsync(T.At(23, 59));

        await service.RefreshAsync(T.At(0, 0, date: T.Today.AddDays(1)));

        Assert.Equal(2, _aladhan.Calls);
        Assert.Equal(T.Today.AddDays(1), _aladhan.LastDate);
    }

    [Fact]
    public async Task Fetches_again_after_moving_more_than_five_km()
    {
        var service = Service();
        await service.RefreshAsync(T.At(9, 0));

        _location.Fix = new LocationFix(new Coordinate(52.09, 5.12), LocationStatus.Allowed);
        await service.RefreshAsync(T.At(9, 5));
        Assert.Equal(1, _aladhan.Calls); // the location is only asked every ten minutes

        await service.RefreshAsync(T.At(9, 10));
        Assert.Equal(2, _aladhan.Calls);
    }

    [Fact]
    public async Task A_fixed_place_wins_over_the_location()
    {
        _preferences.Standalone = new StandaloneSettings { ManualPlace = new NamedPlace("Makkah", new Coordinate(21.42, 39.83)), Method = 4 };
        var service = Service();

        await service.RefreshAsync(T.At(9, 0));

        Assert.Equal(new Coordinate(21.42, 39.83), _aladhan.LastPlace);
        Assert.Equal(4, _aladhan.LastMethod);
        Assert.Equal(0, _location.Calls);
    }

    [Fact]
    public async Task Changing_the_method_fetches_again()
    {
        var service = Service();
        await service.RefreshAsync(T.At(9, 0));

        _preferences.Standalone = new StandaloneSettings { Method = 2 };
        await service.RefreshAsync(T.At(9, 1));

        Assert.Equal(2, _aladhan.Calls);
    }

    [Fact]
    public async Task Tells_when_the_location_is_off()
    {
        _location.Fix = new LocationFix(null, LocationStatus.Denied);
        var service = Service();

        await service.RefreshAsync(T.At(9, 0));

        Assert.Equal(StandaloneStatus.LocationDenied, service.Status);
        Assert.Equal(0, _aladhan.Calls);
    }

    [Fact]
    public async Task Retries_a_minute_after_a_failure()
    {
        _aladhan.Fail = true;
        var service = Service();

        await service.RefreshAsync(T.At(9, 0));
        Assert.Equal(StandaloneStatus.Unavailable, service.Status);

        _aladhan.Fail = false;
        await service.RefreshAsync(T.At(9, 0, 30));
        Assert.Equal(1, _aladhan.Calls);

        await service.RefreshAsync(T.At(9, 1));
        Assert.Equal(2, _aladhan.Calls);
        Assert.Equal(StandaloneStatus.Ready, service.Status);
    }

    [Fact]
    public void Starts_with_todays_saved_day_but_not_yesterdays()
    {
        _preferences.LastStandaloneDay = T.Day();
        Assert.Equal(StandaloneStatus.Ready, Service(T.At(9, 0)).Status);

        var tomorrow = Service(T.At(9, 0, date: T.Today.AddDays(1)));
        Assert.Equal(PrayerDay.Empty, tomorrow.Day);
        Assert.Equal(StandaloneStatus.Waiting, tomorrow.Status);
    }

    private sealed class FakeAladhan : IAladhanClient
    {
        public int Calls { get; private set; }

        public bool Fail { get; set; }

        public DateOnly? LastDate { get; private set; }

        public Coordinate? LastPlace { get; private set; }

        public int? LastMethod { get; private set; }

        public Task<PrayerDay> DayAsync(DateOnly day, Coordinate place, int method, CancellationToken cancellationToken)
        {
            Calls++;
            LastDate = day;
            LastPlace = place;
            LastMethod = method;
            return Fail ? throw new PrayerTimesUnavailableException("offline") : Task.FromResult(T.Day(day));
        }
    }

    private sealed class FakeLocation : ILocationProvider
    {
        public LocationFix Fix { get; set; } = new(null, LocationStatus.Unknown);

        public int Calls { get; private set; }

        public Task<LocationFix> CurrentAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Fix);
        }
    }

    private sealed class MemoryPreferences : IPreferencesStore
    {
        public AppSettings Settings { get; set; } = new();

        public StandaloneSettings Standalone { get; set; } = new();

        public PrayerDay? LastStandaloneDay { get; set; }
    }
}
