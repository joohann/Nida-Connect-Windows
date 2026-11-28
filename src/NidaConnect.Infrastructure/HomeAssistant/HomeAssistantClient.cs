using System.Net.NetworkInformation;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;

namespace NidaConnect.Infrastructure.HomeAssistant;

/// <summary>
/// Home Assistant WebSocket API: authenticates, finds Nida's entities, reads its settings and subscribes to the
/// prayer sensors. Tries the addresses in order (home first, then external or Nabu Casa), moves on when one does
/// not answer in time, and starts again from the top when the network changes. Reconnects with growing pauses
/// and pings to notice dead connections. Runs on the thread that created it (the UI thread), like the macOS app.
/// </summary>
public sealed class HomeAssistantClient : INidaSource, IDisposable
{
    private static readonly TimeSpan HeartbeatEvery = TimeSpan.FromSeconds(30);

    private readonly string _domain;
    private readonly TimeSpan _baseDelay;
    private readonly TimeSpan _maxDelay;
    private readonly ILog _log;
    private readonly SynchronizationContext? _context;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly Dictionary<int, Action<bool, JsonElement>> _pending = [];
    private readonly EntityStates _states = new();

    private IReadOnlyList<ServerAddress> _routes = [];
    private int _routeIndex;
    private IAccessTokenProvider? _auth;
    private ClientWebSocket? _socket;
    private CancellationTokenSource? _connection;
    private bool _authenticated;
    private bool _retryingAuth;
    private bool _awaitingPong;
    private int _nextId = 1;
    private int? _subscriptionId;
    private NidaEntities _entities = new(new Dictionary<Prayer, string>(), null, null, null);
    private TimeSpan _delay;
    private int _generation;
    private DateTimeOffset _lastNetworkChange;

    public HomeAssistantClient(string domain, double reconnectSeconds, double maxReconnectSeconds, ILog log)
    {
        _domain = domain;
        _baseDelay = TimeSpan.FromSeconds(Math.Max(1, reconnectSeconds));
        _maxDelay = TimeSpan.FromSeconds(Math.Max(reconnectSeconds, maxReconnectSeconds));
        _delay = _baseDelay;
        _log = log;
        _context = SynchronizationContext.Current;
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
    }

    public event Action<NidaEvent>? Changed;

    private ServerAddress? Server => _routeIndex < _routes.Count ? _routes[_routeIndex] : null;

    public void Connect(IReadOnlyList<ServerAddress> routes, IAccessTokenProvider auth)
    {
        _routes = routes;
        _auth = auth;
        _routeIndex = 0;
        _retryingAuth = false;
        _delay = _baseDelay;
        Open();
    }

    public void UpdateRoutes(IReadOnlyList<ServerAddress> routes)
    {
        if (routes.SequenceEqual(_routes))
        {
            return;
        }
        var current = Server;
        _routes = routes;
        var index = current is null ? -1 : routes.ToList().IndexOf(current);
        _routeIndex = Math.Max(0, index);
    }

    public void Disconnect()
    {
        Close();
        _routes = [];
        _auth = null;
        Emit(new NidaEvent.State(ConnectionState.NotConfigured));
    }

    public void RefreshSettings()
    {
        if (_authenticated && _entities.EntryId is { } entry)
        {
            LoadSettings(entry);
        }
    }

    public void Dispose()
    {
        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        Close();
        _sendLock.Dispose();
    }

    // Connection

    private void Open() => _ = OpenAsync();

    private async Task OpenAsync()
    {
        Close();
        if (Server is not { } server)
        {
            return;
        }
        var generation = _generation;
        Emit(new NidaEvent.State(ConnectionState.Connecting));
        var connection = new CancellationTokenSource();
        var socket = new ClientWebSocket();
        _connection = connection;
        _socket = socket;

        // A home address that does not answer quickly means we are away: move on to the next one.
        var limit = server.IsLocal ? TimeSpan.FromSeconds(4) : TimeSpan.FromSeconds(12);
        _ = AuthDeadlineAsync(generation, limit);
        try
        {
            await socket.ConnectAsync(server.WebSocketUri, connection.Token).ConfigureAwait(true);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or HttpRequestException)
        {
            if (generation == _generation)
            {
                _log.Info($"ha: {server.Display} not reachable ({e.GetType().Name})");
                Failed();
            }
            return;
        }
        await ReceiveAsync(socket, generation, connection.Token).ConfigureAwait(true);
    }

    private async Task AuthDeadlineAsync(int generation, TimeSpan limit)
    {
        await Task.Delay(limit).ConfigureAwait(true);
        if (generation == _generation && !_authenticated)
        {
            _log.Info("ha: no answer in time");
            Failed();
        }
    }

    private async Task ReceiveAsync(ClientWebSocket socket, int generation, CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        using var message = new MemoryStream();
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(buffer, ct).ConfigureAwait(true);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }
                message.Write(buffer, 0, result.Count);
                if (!result.EndOfMessage)
                {
                    continue;
                }
                var text = Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
                message.SetLength(0);
                if (generation != _generation)
                {
                    return;
                }
                Handle(text, generation);
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or JsonException)
        {
        }
        if (generation == _generation)
        {
            _log.Info("ha: connection closed");
            Failed();
        }
    }

    /// <summary>The current address did not work: try the next one now, or start over after a pause.</summary>
    private void Failed()
    {
        if (!_authenticated && _routeIndex + 1 < _routes.Count)
        {
            _routeIndex++;
            Open();
        }
        else
        {
            _routeIndex = 0;
            ScheduleReconnect(ConnectionState.Unreachable);
        }
    }

    /// <summary>Stops the current connection; anything still running for it sees a new generation and stops.</summary>
    private void Close()
    {
        _generation++;
        _connection?.Cancel();
        _connection?.Dispose();
        _connection = null;
        _socket?.Abort();
        _socket?.Dispose();
        _socket = null;
        _pending.Clear();
        _subscriptionId = null;
        _authenticated = false;
        _awaitingPong = false;
    }

    private void ScheduleReconnect(ConnectionState state)
    {
        Close();
        Emit(new NidaEvent.State(state));
        if (Server is null || state == ConnectionState.AuthFailed)
        {
            return;
        }
        var wait = _delay;
        _delay = TimeSpan.FromTicks(Math.Min(_delay.Ticks * 2, _maxDelay.Ticks));
        _ = ReconnectLaterAsync(wait, _generation);
    }

    private async Task ReconnectLaterAsync(TimeSpan wait, int generation)
    {
        await Task.Delay(wait).ConfigureAwait(true);
        if (generation == _generation)
        {
            Open();
        }
    }

    /// <summary>A new network (other Wi-Fi, VPN, back online): start again with the home address.</summary>
    private void OnNetworkChanged(object? sender, EventArgs e)
    {
        void Restart(object? _)
        {
            var now = DateTimeOffset.Now;
            if (_routes.Count == 0 || now - _lastNetworkChange < TimeSpan.FromSeconds(3))
            {
                return;
            }
            _lastNetworkChange = now;
            _log.Info("ha: network changed, reconnecting");
            _routeIndex = 0;
            _delay = _baseDelay;
            Open();
        }

        if (_context is null)
        {
            Restart(null);
        }
        else
        {
            _context.Post(Restart, null);
        }
    }

    // Messages

    private void Handle(string text, int generation)
    {
        using var json = JsonDocument.Parse(text);
        // Home Assistant may put several messages in one array.
        if (json.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var message in json.RootElement.EnumerateArray())
            {
                if (generation != _generation)
                {
                    return;
                }
                Handle(message, generation);
            }
        }
        else
        {
            Handle(json.RootElement, generation);
        }
    }

    private void Handle(JsonElement message, int generation)
    {
        switch (Text(message, "type"))
        {
            case "auth_required":
                _ = AuthenticateAsync(generation);
                break;
            case "auth_ok":
                _delay = _baseDelay;
                _retryingAuth = false;
                _authenticated = true;
                if (Server is { } server)
                {
                    _log.Info($"ha: signed in at {(server.IsLocal ? "home address" : server.Display)}");
                    Emit(new NidaEvent.Route(server));
                }
                _ = HeartbeatAsync(generation);
                Discover();
                LoadEndpoints();
                break;
            case "auth_invalid":
                _log.Info("ha: access token refused");
                if (_auth?.CanRefresh == true && !_retryingAuth)
                {
                    // An OAuth access token may have expired in between: renew it and try once more.
                    _retryingAuth = true;
                    Open();
                }
                else
                {
                    Close();
                    Emit(new NidaEvent.State(ConnectionState.AuthFailed));
                }
                break;
            case "result":
                if (message.TryGetProperty("id", out var id) && id.TryGetInt32(out var n) && _pending.Remove(n, out var reply))
                {
                    var ok = message.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.True;
                    reply(ok, message.TryGetProperty("result", out var result) ? result.Clone() : default);
                }
                break;
            case "pong":
                _awaitingPong = false;
                break;
            case "event":
                if (message.TryGetProperty("id", out var eventId) && eventId.TryGetInt32(out var subscription)
                    && subscription == _subscriptionId && message.TryGetProperty("event", out var @event))
                {
                    ApplyEntityEvent(@event);
                }
                break;
        }
    }

    private async Task AuthenticateAsync(int generation)
    {
        if (_auth is not { } auth || Server is not { } server)
        {
            return;
        }
        try
        {
            var token = await auth.AccessTokenAsync(_retryingAuth, server, CancellationToken.None).ConfigureAwait(true);
            if (generation == _generation)
            {
                Send(new JsonObject { ["type"] = "auth", ["access_token"] = token }, expectsReply: false);
            }
        }
        catch (CredentialRejectedException)
        {
            if (generation == _generation)
            {
                _log.Info("ha: sign-in refused");
                Close();
                Emit(new NidaEvent.State(ConnectionState.AuthFailed));
            }
        }
        catch (HomeAssistantUnreachableException)
        {
            if (generation == _generation)
            {
                Failed();
            }
        }
    }

    private int Send(JsonObject payload, Action<bool, JsonElement>? reply = null, bool expectsReply = true)
    {
        var id = 0;
        if (expectsReply)
        {
            id = _nextId++;
            payload["id"] = id;
            if (reply is not null)
            {
                _pending[id] = reply;
            }
        }
        if (_socket is { } socket)
        {
            _ = SendAsync(socket, payload.ToJsonString());
        }
        return id;
    }

    private async Task SendAsync(ClientWebSocket socket, string text)
    {
        await _sendLock.WaitAsync().ConfigureAwait(true);
        try
        {
            if (socket.State == WebSocketState.Open)
            {
                await socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None).ConfigureAwait(true);
            }
        }
        catch (Exception e) when (e is WebSocketException or ObjectDisposedException or OperationCanceledException)
        {
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task HeartbeatAsync(int generation)
    {
        while (true)
        {
            await Task.Delay(HeartbeatEvery).ConfigureAwait(true);
            if (generation != _generation)
            {
                return;
            }
            if (_awaitingPong)
            {
                _log.Info("ha: no pong, reconnecting");
                _routeIndex = 0;
                ScheduleReconnect(ConnectionState.Unreachable);
                return;
            }
            _awaitingPong = true;
            Send(new JsonObject { ["type"] = "ping" });
        }
    }

    /// <summary>Home Assistant's internal, external and Nabu Casa addresses, and its home location.</summary>
    private void LoadEndpoints()
    {
        Send(new JsonObject { ["type"] = "get_config" }, (ok, config) =>
            Send(new JsonObject { ["type"] = "cloud/status" }, (cloudOk, cloud) =>
            {
                var c = ok && config.ValueKind == JsonValueKind.Object ? config : default;
                string? Url(string? value) => ServerAddress.Parse(value) is null ? null : value;
                string? cloudUrl = null;
                if (cloudOk && cloud.ValueKind == JsonValueKind.Object
                    && cloud.TryGetProperty("logged_in", out var loggedIn) && loggedIn.ValueKind == JsonValueKind.True
                    && !(cloud.TryGetProperty("remote_enabled", out var remote) && remote.ValueKind == JsonValueKind.False)
                    && Text(cloud, "remote_domain") is { Length: > 0 } domain)
                {
                    cloudUrl = Url("https://" + domain);
                }
                var name = c.ValueKind == JsonValueKind.Object ? Text(c, "location_name") : null;
                Emit(new NidaEvent.Endpoints(new HaEndpoints(
                    c.ValueKind == JsonValueKind.Object ? Url(Text(c, "internal_url")) : null,
                    c.ValueKind == JsonValueKind.Object ? Url(Text(c, "external_url")) : null,
                    cloudUrl,
                    string.IsNullOrEmpty(name) ? null : name)));
                if (c.ValueKind == JsonValueKind.Object
                    && c.TryGetProperty("latitude", out var lat) && lat.TryGetDouble(out var latitude)
                    && c.TryGetProperty("longitude", out var lon) && lon.TryGetDouble(out var longitude))
                {
                    Emit(new NidaEvent.HaHome(new Coordinate(latitude, longitude)));
                }
            }));
    }

    // Nida

    /// <summary>Finds Nida's entities through the entity registry (stable unique ids, survives renames).</summary>
    private void Discover()
    {
        Send(new JsonObject { ["type"] = "config/entity_registry/list" }, (ok, result) =>
        {
            var found = ok ? NidaEntities.FromRegistry(result, _domain) : null;
            if (found is { IsComplete: true })
            {
                EntitiesFound(found);
            }
            else
            {
                // The registry is not readable for this user: fall back to Nida's default entity ids.
                Send(new JsonObject { ["type"] = "config_entries/get", ["domain"] = _domain }, (entriesOk, entries) =>
                {
                    var entry = entriesOk && entries.ValueKind == JsonValueKind.Array && entries.GetArrayLength() > 0
                        ? Text(entries[0], "entry_id") : null;
                    EntitiesFound(NidaEntities.Defaults(_domain, entry));
                });
            }
        });
    }

    private void EntitiesFound(NidaEntities found)
    {
        _entities = found;
        _states.Clear();
        if (found.EntryId is { } entry)
        {
            LoadSettings(entry);
        }
        var ids = new JsonArray([.. found.All.Select(id => (JsonNode?)JsonValue.Create(id))]);
        _subscriptionId = Send(new JsonObject { ["type"] = "subscribe_entities", ["entity_ids"] = ids }, (ok, _) =>
            Emit(new NidaEvent.State(ok ? ConnectionState.Connected : ConnectionState.NidaNotFound)));
    }

    private void LoadSettings(string entry)
    {
        Send(new JsonObject { ["type"] = $"{_domain}/get_settings", ["entry_id"] = entry }, (ok, result) =>
        {
            if (!ok)
            {
                return;
            }
            var options = NidaOptions.Parse(result);
            Emit(new NidaEvent.PreAdhan(options.PreAdhan()));
            Emit(new NidaEvent.Audio(options.Audio()));
            Emit(new NidaEvent.Calculation(options.Method, options.Home));
        });
    }

    private void ApplyEntityEvent(JsonElement @event)
    {
        _states.Apply(@event);
        var day = _entities.Day(_states.Current);
        if (day.Times.IsEmpty && (_states.Current.Count > 0 || @event.TryGetProperty("a", out _)))
        {
            Emit(new NidaEvent.State(ConnectionState.NidaNotFound));
            return;
        }
        Emit(new NidaEvent.State(ConnectionState.Connected));
        Emit(new NidaEvent.Day(day));
    }

    private void Emit(NidaEvent e) => Changed?.Invoke(e);

    private static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
