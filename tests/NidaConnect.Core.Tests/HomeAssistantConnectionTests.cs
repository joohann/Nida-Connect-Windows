using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Standalone;
using NidaConnect.Core.State;

namespace NidaConnect.Core.Tests;

public class HomeAssistantConnectionTests
{
    private readonly FakeSource _source = new();
    private readonly MemoryCredentials _credentials = new();
    private readonly MemoryPreferences _preferences = new();
    private readonly List<HaCredential> _revoked = [];

    private HomeAssistantConnection Connection(DateTimeOffset? now = null) => new(
        _source, _credentials, _preferences, new FakeSignIn(),
        (credential, _) => new FakeAuth(),
        (_, credential) => { _revoked.Add(credential); return Task.CompletedTask; },
        T.Calendar, now ?? T.At(9, 0), NullLog.Instance);

    [Fact]
    public void Without_address_and_credential_it_does_not_connect()
    {
        var connection = Connection();
        connection.Start();

        Assert.False(connection.IsConfigured);
        Assert.Null(_source.Routes);
    }

    [Fact]
    public void A_token_is_saved_and_connects_to_the_address()
    {
        var connection = Connection();

        Assert.True(connection.SaveToken("192.168.0.200:8123", "  secret  "));

        Assert.Equal(new HaCredential.LongLived("secret"), _credentials.Stored);
        Assert.Equal("http://192.168.0.200:8123", _preferences.ServerAddress);
        Assert.Equal(["http://192.168.0.200:8123"], _source.Routes!.Select(r => r.ToString()));
        Assert.Equal(SignInMethod.Token, connection.SignedInWith);
    }

    [Fact]
    public void A_bad_address_or_empty_token_is_refused()
    {
        var connection = Connection();

        Assert.False(connection.SaveToken("ftp://x", "secret"));
        Assert.False(connection.SaveToken("homeassistant.local", " "));
        Assert.Null(_credentials.Stored);
    }

    [Fact]
    public async Task Browser_sign_in_keeps_the_refresh_token()
    {
        var connection = Connection();

        await connection.SignInAsync("homeassistant.local:8123", _ => { }, CancellationToken.None);

        Assert.IsType<HaCredential.OAuth>(_credentials.Stored);
        Assert.Equal(SignInMethod.LoginPage, connection.SignedInWith);
        Assert.NotNull(_source.Routes);
    }

    [Fact]
    public void Nidas_day_and_pre_adhan_are_kept_for_offline_starts()
    {
        var connection = Connection();
        connection.SaveToken("homeassistant.local", "t");

        _source.Raise(new NidaEvent.State(ConnectionState.Connected));
        _source.Raise(new NidaEvent.Day(T.Day()));
        _source.Raise(new NidaEvent.PreAdhan(T.PreAdhan(first: 20)));

        Assert.Equal(ConnectionState.Connected, connection.State);
        Assert.Equal(T.Day(), _preferences.LastNidaDay);
        Assert.Equal(T.PreAdhan(first: 20), _preferences.LastNidaPreAdhan);

        var restarted = Connection(T.At(10, 0));
        Assert.Equal(T.Day(), restarted.Day);
        Assert.Equal(T.PreAdhan(first: 20), restarted.PreAdhan);
        Assert.Equal(PrayerDay.Empty, Connection(T.At(10, 0, date: T.Today.AddDays(1))).Day);
    }

    [Fact]
    public void New_endpoints_update_the_routes()
    {
        var connection = Connection();
        connection.SaveToken("https://ha.example.nl", "t");

        _source.Raise(new NidaEvent.Endpoints(new HaEndpoints("http://192.168.0.200:8123", null, null, null)));

        Assert.Equal(["http://192.168.0.200:8123", "https://ha.example.nl"], _source.UpdatedRoutes!.Select(r => r.ToString()));
        Assert.NotNull(_preferences.Endpoints);
    }

    [Fact]
    public void Sign_out_revokes_and_forgets_everything()
    {
        var connection = Connection();
        connection.SaveToken("homeassistant.local", "t");

        connection.SignOut();

        Assert.Single(_revoked);
        Assert.Null(_credentials.Stored);
        Assert.Null(_preferences.ServerAddress);
        Assert.False(connection.IsConfigured);
        Assert.True(_source.Disconnected);
    }

    [Fact]
    public void Coordinator_uses_nidas_times_once_signed_in()
    {
        var standalone = new StandaloneDayService(new NoAladhan(), new LocationTracker(new NoLocation(), NullLog.Instance), _preferences, T.Calendar, T.At(9, 0));
        var connection = Connection();
        var away = new AwayFromHome(new NoAladhan(), new LocationTracker(new NoLocation(), NullLog.Instance), connection, 15, T.Calendar, NullLog.Instance);
        var coordinator = new PrayerCoordinator(_preferences, standalone, connection, away, NullLog.Instance);
        Assert.False(coordinator.UsesHomeAssistant);
        Assert.Equal(_preferences.Standalone.PreAdhan, coordinator.PreAdhan);

        connection.SaveToken("homeassistant.local", "t");
        _source.Raise(new NidaEvent.Day(T.Day()));
        _source.Raise(new NidaEvent.PreAdhan(T.PreAdhan(first: 15)));

        Assert.True(coordinator.UsesHomeAssistant);
        Assert.Equal(T.Day(), coordinator.Day);
        Assert.Equal(T.PreAdhan(first: 15), coordinator.PreAdhan);
    }

    internal sealed class FakeSource : INidaSource
    {
        public event Action<NidaEvent>? Changed;

        public IReadOnlyList<ServerAddress>? Routes { get; private set; }

        public IReadOnlyList<ServerAddress>? UpdatedRoutes { get; private set; }

        public bool Disconnected { get; private set; }

        public void Connect(IReadOnlyList<ServerAddress> routes, IAccessTokenProvider auth) => Routes = routes;

        public void UpdateRoutes(IReadOnlyList<ServerAddress> routes) => UpdatedRoutes = routes;

        public void Disconnect() => Disconnected = true;

        public void RefreshSettings()
        {
        }

        public void Raise(NidaEvent e) => Changed?.Invoke(e);
    }

    internal sealed class MemoryCredentials : ICredentialStore
    {
        public HaCredential? Stored { get; private set; }

        public HaCredential? Load() => Stored;

        public void Save(HaCredential credential) => Stored = credential;

        public void Delete() => Stored = null;
    }

    internal sealed class FakeSignIn : ISignInFlow
    {
        public Task<SignInResult> RunAsync(ServerAddress server, Action<Uri> openBrowser, CancellationToken cancellationToken) =>
            Task.FromResult(new SignInResult(new HaCredential.OAuth("refresh", "http://127.0.0.1:47815/"), "access", T.At(10, 0)));
    }

    internal sealed class FakeAuth : IAccessTokenProvider
    {
        public bool CanRefresh => false;

        public Task<string> AccessTokenAsync(bool forceRefresh, ServerAddress server, CancellationToken cancellationToken) => Task.FromResult("t");
    }

    private sealed class NoAladhan : IAladhanClient
    {
        public Task<PrayerDay> DayAsync(DateOnly day, Coordinate place, int method, CancellationToken cancellationToken) =>
            throw new PrayerTimesUnavailableException();
    }

    private sealed class NoLocation : ILocationProvider
    {
        public Task<LocationFix> CurrentAsync(CancellationToken cancellationToken) => Task.FromResult(new LocationFix(null, LocationStatus.Unknown));
    }
}
