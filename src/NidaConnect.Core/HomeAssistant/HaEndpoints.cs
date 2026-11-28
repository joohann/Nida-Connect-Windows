namespace NidaConnect.Core.HomeAssistant;

/// <summary>Home Assistant's own addresses as it reports them, plus its name. Value object.</summary>
public sealed record HaEndpoints(string? InternalUrl, string? ExternalUrl, string? CloudUrl, string? LocationName)
{
    public static HaEndpoints None { get; } = new(null, null, null, null);

    /// <summary>Every address to try, local ones first, starting with the one the user picked.</summary>
    public IReadOnlyList<ServerAddress> Routes(ServerAddress primary)
    {
        var all = new List<ServerAddress> { primary };
        foreach (var url in new[] { InternalUrl, ExternalUrl, CloudUrl })
        {
            if (ServerAddress.Parse(url) is { } address && !all.Contains(address))
            {
                all.Add(address);
            }
        }
        return [.. all.Where(a => a.IsLocal), .. all.Where(a => !a.IsLocal)];
    }

    public bool IsCloud(ServerAddress address) => ServerAddress.Parse(CloudUrl) == address;
}
