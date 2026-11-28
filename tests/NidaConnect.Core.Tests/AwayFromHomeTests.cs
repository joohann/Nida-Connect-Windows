using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;

namespace NidaConnect.Core.Tests;

public class AwayFromHomeTests
{
    private static readonly Coordinate Home = new(52.18, 5.00);
    private static readonly Coordinate NearHome = new(52.12, 5.12);   // about 10 km away
    private static readonly Coordinate Amsterdam = new(52.37, 4.90);  // about 22 km away

    private readonly HomeAssistantConnectionTests.FakeSource _source = new();
    private readonly MemoryPreferences _preferences = new();
    private readonly Fixes _location = new();
    private readonly Aladhan _aladhan = new();
    private readonly HomeAssistantConnection _connection;
    private readonly AwayFromHome _away;

    public AwayFromHomeTests()
    {
        _connection = new HomeAssistantConnection(_source, new HomeAssistantConnectionTests.MemoryCredentials(), _preferences,
            new HomeAssistantConnectionTests.FakeSignIn(), (_, _) => new HomeAssistantConnectionTests.FakeAuth(),
            (_, _) => Task.CompletedTask, T.Calendar, T.At(9, 0), NullLog.Instance);
        _connection.SaveToken("homeassistant.local", "t");
        _source.Raise(new NidaEvent.Calculation(13, Home));
        _away = new AwayFromHome(_aladhan, new LocationTracker(_location, NullLog.Instance), _connection, 15, T.Calendar, NullLog.Instance);
    }

    [Fact]
    public async Task Within_the_distance_it_stays_at_home()
    {
        _location.Place = NearHome;

        await _away.RefreshAsync(T.At(9, 0));

        Assert.Null(_away.Away);
        Assert.Equal(0, _aladhan.Calls);
    }

    [Fact]
    public async Task Beyond_the_distance_it_fetches_times_for_here_with_nidas_method()
    {
        _location.Place = Amsterdam;

        await _away.RefreshAsync(T.At(9, 0));
        await _away.RefreshAsync(T.At(9, 1));

        Assert.InRange(_away.Away!.DistanceKm, 20, 25);
        Assert.Equal(T.Day(), _away.Day);
        Assert.Equal(1, _aladhan.Calls);
        Assert.Equal(13, _aladhan.Method);
        Assert.Equal(Amsterdam.Rounded, _aladhan.Place);
    }

    [Fact]
    public async Task Coming_home_switches_back_to_nida()
    {
        _location.Place = Amsterdam;
        await _away.RefreshAsync(T.At(9, 0));

        _location.Place = NearHome;
        await _away.RefreshAsync(T.At(9, 11));

        Assert.Null(_away.Away);
        Assert.Equal(PrayerDay.Empty, _away.Day);
    }

    [Fact]
    public async Task Without_a_home_location_it_cannot_tell()
    {
        var connection = new HomeAssistantConnection(new HomeAssistantConnectionTests.FakeSource(), new HomeAssistantConnectionTests.MemoryCredentials(),
            new MemoryPreferences(), new HomeAssistantConnectionTests.FakeSignIn(), (_, _) => new HomeAssistantConnectionTests.FakeAuth(),
            (_, _) => Task.CompletedTask, T.Calendar, T.At(9, 0), NullLog.Instance);
        var away = new AwayFromHome(_aladhan, new LocationTracker(_location, NullLog.Instance), connection, 15, T.Calendar, NullLog.Instance);
        _location.Place = Amsterdam;

        await away.RefreshAsync(T.At(9, 0));

        Assert.Null(away.Away);
    }

    [Fact]
    public async Task Coordinator_uses_the_away_times_and_keeps_nidas_pre_adhan()
    {
        var nidaDay = T.Day(T.Today);
        _source.Raise(new NidaEvent.Day(new PrayerDay(nidaDay.Times.ToDictionary(p => p.Key, p => p.Value.AddMinutes(1)))));
        _source.Raise(new NidaEvent.PreAdhan(T.PreAdhan(first: 20)));
        var standalone = new StandaloneDayService(_aladhan, new LocationTracker(_location, NullLog.Instance), _preferences, T.Calendar, T.At(9, 0));
        var coordinator = new PrayerCoordinator(_preferences, standalone, _connection, _away, NullLog.Instance);
        _location.Place = Amsterdam;

        await _away.RefreshAsync(T.At(9, 0));

        Assert.Equal(T.Day(), coordinator.Day);
        Assert.NotNull(coordinator.Away);
        Assert.Equal(T.PreAdhan(first: 20), coordinator.PreAdhan);
    }

    private sealed class Fixes : ILocationProvider
    {
        public Coordinate? Place { get; set; }

        public Task<LocationFix> CurrentAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new LocationFix(Place, Place is null ? LocationStatus.Unknown : LocationStatus.Allowed));
    }

    private sealed class Aladhan : IAladhanClient
    {
        public int Calls { get; private set; }

        public int Method { get; private set; }

        public Coordinate Place { get; private set; }

        public Task<PrayerDay> DayAsync(DateOnly day, Coordinate place, int method, CancellationToken cancellationToken)
        {
            Calls++;
            Method = method;
            Place = place;
            return Task.FromResult(T.Day(day));
        }
    }
}
