using System.Diagnostics.CodeAnalysis;

namespace NidaConnect.Core.HomeAssistant;

/// <summary>Where Home Assistant lives. Value object; validates and normalises the address.</summary>
public sealed record ServerAddress
{
    private ServerAddress(Uri baseUri) => BaseUri = baseUri;

    public Uri BaseUri { get; }

    public bool IsLocal => IsLocalHost(BaseUri.Host);

    public bool IsEncrypted => BaseUri.Scheme == Uri.UriSchemeHttps;

    public Uri WebSocketUri => new UriBuilder(BaseUri)
    {
        Scheme = IsEncrypted ? "wss" : "ws",
        Path = BaseUri.AbsolutePath.TrimEnd('/') + "/api/websocket",
    }.Uri;

    /// <summary>Host and port, for display.</summary>
    public string Display => BaseUri.IsDefaultPort ? BaseUri.Host : $"{BaseUri.Host}:{BaseUri.Port}";

    /// <summary>An address under the base, such as "auth/token".</summary>
    public Uri Resolve(string path) => new(BaseUri.AbsoluteUri.TrimEnd('/') + "/" + path.TrimStart('/'));

    /// <summary>
    /// Accepts "https://ha.example.nl", "http://192.168.1.10:8123" or an address without scheme. Without scheme,
    /// a local address (homeassistant.local, an IP, a bare name) gets http like a default install; anything else https.
    /// </summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out ServerAddress? address)
    {
        address = null;
        var s = text?.Trim().TrimEnd('/') ?? string.Empty;
        if (s.Length == 0)
        {
            return false;
        }
        if (!s.Contains("://", StringComparison.Ordinal))
        {
            var host = Uri.TryCreate("http://" + s, UriKind.Absolute, out var probe) ? probe.Host : string.Empty;
            s = (IsLocalHost(host) ? "http://" : "https://") + s;
        }
        if (!Uri.TryCreate(s, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrEmpty(uri.Host)
            || uri.Query.Length > 0 || uri.Fragment.Length > 0 || uri.UserInfo.Length > 0)
        {
            return false;
        }
        address = new ServerAddress(uri);
        return true;
    }

    public static ServerAddress? Parse(string? text) => TryParse(text, out var address) ? address : null;

    public static bool IsLocalHost(string host)
    {
        var h = host.ToLowerInvariant();
        if (h.Length == 0)
        {
            return false;
        }
        if (h.EndsWith(".local", StringComparison.Ordinal) || h == "localhost" || !h.Contains('.', StringComparison.Ordinal))
        {
            return true;
        }
        var parts = h.Split('.').Select(p => int.TryParse(p, out var n) ? n : -1).ToArray();
        if (parts.Length != 4 || parts.Any(p => p < 0))
        {
            return false;
        }
        return parts[0] == 10 || parts[0] == 127 || (parts[0] == 192 && parts[1] == 168)
            || (parts[0] == 172 && parts[1] is >= 16 and <= 31) || (parts[0] == 169 && parts[1] == 254);
    }

    public bool Equals(ServerAddress? other) => other is not null && Uri.Compare(BaseUri, other.BaseUri,
        UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(BaseUri.GetLeftPart(UriPartial.Path).TrimEnd('/'));

    public override string ToString() => BaseUri.AbsoluteUri.TrimEnd('/');
}
