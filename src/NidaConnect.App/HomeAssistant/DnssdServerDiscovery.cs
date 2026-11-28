using Microsoft.UI.Dispatching;
using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.HomeAssistant;
using Windows.Devices.Enumeration;

namespace NidaConnect.App.HomeAssistant;

/// <summary>
/// Finds Home Assistant on the local network through Windows' own DNS-SD (Bonjour) support: Home Assistant
/// announces itself as <c>_home-assistant._tcp</c> with its addresses, name and version in the TXT record.
/// </summary>
internal sealed class DnssdServerDiscovery(DispatcherQueue dispatcher, ILog log) : IServerDiscovery
{
    /// <summary>Windows' protocol id for DNS-SD association endpoints.</summary>
    private const string DnssdProtocol = "{4526e8c1-8aac-4153-9b16-55e86ada0e54}";
    private const string HostNameKey = "System.Devices.Dnssd.HostName";
    private const string InstanceNameKey = "System.Devices.Dnssd.InstanceName";
    private const string TextKey = "System.Devices.Dnssd.TextAttributes";

    private static readonly string Query =
        $"System.Devices.AepService.ProtocolId:=\"{DnssdProtocol}\" AND System.Devices.Dnssd.Domain:=\"local\" "
        + $"AND System.Devices.Dnssd.ServiceName:=\"{DiscoveredServer.ServiceType}\"";

    private static readonly string[] Properties = [HostNameKey, InstanceNameKey, TextKey, "System.Devices.Dnssd.PortNumber"];

    private readonly Dictionary<string, DeviceInformation> _devices = [];
    private DeviceWatcher? _watcher;

    /// <summary>How many users want the search: the connect window and home detection for playback.</summary>
    private int _users;

    public event Action? Changed;

    public IReadOnlyList<DiscoveredServer> Servers { get; private set; } = [];

    public void StartSearching()
    {
        _users++;
        if (_watcher is not null)
        {
            return;
        }
        _watcher = DeviceInformation.CreateWatcher(Query, Properties, DeviceInformationKind.AssociationEndpointService);
        _watcher.Added += (_, info) => OnUi(() => _devices[info.Id] = info);
        _watcher.Updated += (_, update) => OnUi(() =>
        {
            if (_devices.TryGetValue(update.Id, out var info))
            {
                info.Update(update);
            }
        });
        _watcher.Removed += (_, update) => OnUi(() => _devices.Remove(update.Id));
        _watcher.Start();
        log.Info("discovery: searching");
    }

    public void StopSearching()
    {
        _users = Math.Max(0, _users - 1);
        if (_users > 0)
        {
            return;
        }
        if (_watcher is { Status: DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted })
        {
            _watcher.Stop();
        }
        _watcher = null;
    }

    /// <summary>Watcher events arrive on a background thread; the list is kept on the UI thread.</summary>
    private void OnUi(Action change) => dispatcher.TryEnqueue(() =>
    {
        change();
        Publish();
    });

    private void Publish()
    {
        var found = _devices.Values.Select(Server).OfType<DiscoveredServer>()
            .GroupBy(s => s.Id).Select(g => g.First())
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        if (found.SequenceEqual(Servers))
        {
            return;
        }
        Servers = found;
        log.Info($"discovery: {found.Count} found");
        foreach (var server in found)
        {
            log.Info($"discovery: {server.Name} at {server.Address}");
        }
        Changed?.Invoke();
    }

    private static DiscoveredServer? Server(DeviceInformation info)
    {
        var txt = info.Properties.TryGetValue(TextKey, out var text) && text is string[] entries ? entries : [];
        var host = info.Properties.TryGetValue(HostNameKey, out var h) ? h as string : null;
        var instance = info.Properties.TryGetValue(InstanceNameKey, out var n) && n is string name ? name : info.Name;
        return DiscoveredServer.FromAnnouncement(DiscoveredServer.ParseTxt(txt), instance, host);
    }
}
