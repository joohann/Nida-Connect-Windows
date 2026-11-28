namespace NidaConnect.Core.HomeAssistant;

/// <summary>A Home Assistant found on the local network. Value object.</summary>
/// <param name="Id">Home Assistant's uuid, or the address when it has none.</param>
/// <param name="Address">The address to use: with the .local host name when there is one, else as announced.</param>
/// <param name="IpAddress">The IP address Home Assistant announced, when <paramref name="Address"/> uses the host name.</param>
public sealed record DiscoveredServer(string Id, string Name, string Address, string? Version, string? IpAddress)
{
    public const string ServiceType = "_home-assistant._tcp";

    /// <summary>The TXT keys that may hold an address, in order of preference.</summary>
    private static readonly string[] AddressKeys = ["internal_url", "base_url", "external_url"];

    /// <summary>
    /// From the DNS-SD announcement. Home Assistant puts its addresses, name and version in the TXT record; only
    /// addresses it publishes itself are used. Null when it announces no usable address.
    /// </summary>
    public static DiscoveredServer? FromAnnouncement(IReadOnlyDictionary<string, string> txt, string instanceName, string? hostName)
    {
        ArgumentNullException.ThrowIfNull(txt);
        var address = AddressKeys
            .Select(key => txt.TryGetValue(key, out var value) ? value.Trim() : string.Empty)
            .FirstOrDefault(value => ServerAddress.Parse(value) is not null);
        if (address is null)
        {
            return null;
        }
        var name = txt.TryGetValue("location_name", out var location) && location.Length > 0 ? location : instanceName;
        var server = new DiscoveredServer(
            txt.TryGetValue("uuid", out var uuid) && uuid.Length > 0 ? uuid : address,
            string.IsNullOrEmpty(name) ? address : name,
            address,
            txt.TryGetValue("version", out var version) ? version : null,
            null);
        return server.WithHostName(hostName);
    }

    /// <summary>The same address with an announced IP replaced by a readable .local host name, keeping scheme and port.</summary>
    public DiscoveredServer WithHostName(string? hostName)
    {
        var host = hostName?.TrimEnd('.').ToLowerInvariant();
        if (string.IsNullOrEmpty(host) || !host.EndsWith(".local", StringComparison.Ordinal) || IsMachineName(host)
            || !Uri.TryCreate(Address, UriKind.Absolute, out var uri) || uri.HostNameType != UriHostNameType.IPv4)
        {
            return this;
        }
        var named = new UriBuilder(uri) { Host = host }.Uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        return this with { Address = named, IpAddress = uri.Host };
    }

    /// <summary>
    /// Home Assistant OS announces its uuid as host name (such as "f29e…dddf.local"): stable, but meaningless to
    /// people, so the announced address is shown instead.
    /// </summary>
    private static bool IsMachineName(string host)
    {
        var label = host[..^".local".Length];
        return label.Length >= 32 && label.All(char.IsAsciiHexDigit);
    }

    /// <summary>Parses TXT entries such as "location_name=Thuis".</summary>
    public static IReadOnlyDictionary<string, string> ParseTxt(IEnumerable<string> entries)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            var parts = entry.Split('=', 2);
            if (parts[0].Length > 0 && !map.ContainsKey(parts[0]))
            {
                map[parts[0]] = parts.Length > 1 ? parts[1] : string.Empty;
            }
        }
        return map;
    }
}

/// <summary>Finds Home Assistant on the local network, like the Home Assistant apps do.</summary>
public interface IServerDiscovery
{
    /// <summary>One entry per Home Assistant, sorted by name.</summary>
    IReadOnlyList<DiscoveredServer> Servers { get; }

    event Action? Changed;

    void StartSearching();

    void StopSearching();
}
