using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Sounds;
using NidaConnect.Core.State;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.HomeAssistant;

public enum SignInMethod
{
    None,
    LoginPage,
    Token,
}

/// <summary>
/// The connection to Nida in Home Assistant: the address and credential, signing in and out, and the latest data
/// Nida reported. The last prayer day and pre-adhan settings are kept, so the app starts with times offline.
/// </summary>
public sealed class HomeAssistantConnection
{
    private readonly INidaSource _source;
    private readonly ICredentialStore _credentials;
    private readonly IPreferencesStore _preferences;
    private readonly ISignInFlow _signIn;
    private readonly Func<HaCredential, (string Token, DateTimeOffset Expires)?, IAccessTokenProvider> _auth;
    private readonly Func<ServerAddress, HaCredential, Task> _revoke;
    private readonly ILog _log;
    private HaCredential? _credential;
    private Coordinate? _nidaHome;
    private Coordinate? _haHome;

    public HomeAssistantConnection(INidaSource source, ICredentialStore credentials, IPreferencesStore preferences,
        ISignInFlow signIn, Func<HaCredential, (string Token, DateTimeOffset Expires)?, IAccessTokenProvider> auth,
        Func<ServerAddress, HaCredential, Task> revoke, LocalCalendar calendar, DateTimeOffset now, ILog log)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(calendar);
        _source = source;
        _credentials = credentials;
        _preferences = preferences;
        _signIn = signIn;
        _auth = auth;
        _revoke = revoke;
        _log = log;
        _credential = credentials.Load();
        Server = ServerAddress.Parse(preferences.ServerAddress);
        Endpoints = preferences.Endpoints ?? HaEndpoints.None;
        PreAdhan = preferences.LastNidaPreAdhan ?? PreAdhanSettings.NidaDefault;
        // Only today's saved times are worth showing before Nida answers.
        var saved = preferences.LastNidaDay;
        Day = saved?.TimeOf(Prayer.Fajr) is { } fajr && calendar.DateOf(fajr) == calendar.DateOf(now) ? saved : PrayerDay.Empty;
        source.Changed += Handle;
    }

    /// <summary>Something changed: the state, the times or the settings.</summary>
    public event Action? Changed;

    public ConnectionState State { get; private set; } = ConnectionState.NotConfigured;

    public ServerAddress? Server { get; private set; }

    /// <summary>The address the live connection uses: home, external or Nabu Casa.</summary>
    public ServerAddress? Route { get; private set; }

    public HaEndpoints Endpoints { get; private set; }

    public PrayerDay Day { get; private set; }

    public PreAdhanSettings PreAdhan { get; private set; }

    public NidaAudioSettings Audio { get; private set; } = NidaAudioSettings.NidaDefault;

    public int Method { get; private set; } = 3;

    /// <summary>Nida's own location, or Home Assistant's home when Nida follows it.</summary>
    public Coordinate? Home => _nidaHome ?? _haHome;

    public bool IsConfigured => Server is not null && _credential is not null;

    public SignInMethod SignedInWith => _credential switch
    {
        HaCredential.OAuth => SignInMethod.LoginPage,
        HaCredential.LongLived => SignInMethod.Token,
        _ => SignInMethod.None,
    };

    public RouteKind? RouteKind => Route is not { } route || State != ConnectionState.Connected ? null
        : Endpoints.IsCloud(route) ? Sounds.RouteKind.NabuCasa
        : route.IsLocal ? Sounds.RouteKind.Home
        : Sounds.RouteKind.External;

    public void Start() => ConnectIfConfigured();

    /// <summary>Saves the address and a long-lived token and connects. False when the address or token is not valid.</summary>
    public bool SaveToken(string address, string token)
    {
        if (ServerAddress.Parse(address) is not { } server || string.IsNullOrWhiteSpace(token))
        {
            return false;
        }
        Use(server, new HaCredential.LongLived(token.Trim()), seed: null);
        return true;
    }

    /// <summary>Opens Home Assistant's login page in the browser and waits for the answer.</summary>
    /// <exception cref="SignInException">The sign-in did not finish.</exception>
    public async Task SignInAsync(string address, Action<Uri> openBrowser, CancellationToken cancellationToken)
    {
        if (ServerAddress.Parse(address) is not { } server)
        {
            throw new SignInException(SignInError.Unreachable, "Not a valid address.");
        }
        var result = await _signIn.RunAsync(server, openBrowser, cancellationToken).ConfigureAwait(true);
        Use(server, result.Credential, (result.AccessToken, result.Expires));
    }

    /// <summary>Signs out: revokes a login-page sign-in in Home Assistant and forgets everything stored.</summary>
    public void SignOut()
    {
        if (Server is { } server && _credential is { } credential)
        {
            _ = _revoke(server, credential);
        }
        _credentials.Delete();
        _credential = null;
        _preferences.ServerAddress = null;
        _preferences.Endpoints = null;
        Server = null;
        Route = null;
        Endpoints = HaEndpoints.None;
        _source.Disconnect();
        _log.Info("ha: signed out");
        Changed?.Invoke();
    }

    /// <summary>Re-reads Nida's settings, which change without a state event.</summary>
    public void RefreshSettings() => _source.RefreshSettings();

    /// <summary>Re-reads Nida's settings when connected; otherwise tries to connect again at once.</summary>
    public void Refresh()
    {
        if (State == ConnectionState.Connected)
        {
            RefreshSettings();
        }
        else
        {
            ConnectIfConfigured();
        }
    }

    private void Use(ServerAddress server, HaCredential credential, (string Token, DateTimeOffset Expires)? seed)
    {
        if (server != Server && !Endpoints.Routes(server).Contains(Server ?? server))
        {
            // Another Home Assistant: its old addresses no longer apply.
            Endpoints = HaEndpoints.None;
            _preferences.Endpoints = null;
        }
        _credentials.Save(credential);
        _credential = credential;
        _preferences.ServerAddress = server.ToString();
        Server = server;
        _log.Info($"ha: signed in with {(credential is HaCredential.OAuth ? "login page" : "token")}");
        ConnectIfConfigured(seed);
        Changed?.Invoke();
    }

    private void ConnectIfConfigured((string Token, DateTimeOffset Expires)? seed = null)
    {
        if (Server is not { } server || _credential is not { } credential)
        {
            State = ConnectionState.NotConfigured;
            return;
        }
        _source.Connect(Endpoints.Routes(server), _auth(credential, seed));
    }

    private void Handle(NidaEvent e)
    {
        switch (e)
        {
            case NidaEvent.State state:
                if (state.Value != State)
                {
                    _log.Info($"ha: {state.Value}");
                }
                State = state.Value;
                break;
            case NidaEvent.Day day:
                if (day.Value.Equals(Day))
                {
                    return;
                }
                Day = day.Value;
                if (day.Value.IsComplete)
                {
                    _preferences.LastNidaDay = day.Value;
                }
                break;
            case NidaEvent.PreAdhan preAdhan:
                if (preAdhan.Value.Equals(PreAdhan))
                {
                    return;
                }
                PreAdhan = preAdhan.Value;
                _preferences.LastNidaPreAdhan = preAdhan.Value;
                break;
            case NidaEvent.Audio audio:
                Audio = audio.Value;
                break;
            case NidaEvent.Calculation calculation:
                Method = calculation.Method;
                _nidaHome = calculation.NidaHome;
                break;
            case NidaEvent.HaHome home:
                _haHome = home.Value;
                break;
            case NidaEvent.Route route:
                Route = route.Value;
                break;
            case NidaEvent.Endpoints endpoints:
                if (endpoints.Value.Equals(Endpoints))
                {
                    return;
                }
                Endpoints = endpoints.Value;
                _preferences.Endpoints = endpoints.Value;
                if (Server is { } server)
                {
                    _source.UpdateRoutes(endpoints.Value.Routes(server));
                }
                break;
        }
        Changed?.Invoke();
    }
}
