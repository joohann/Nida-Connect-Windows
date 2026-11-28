namespace NidaConnect.Core.HomeAssistant;

/// <summary>What the browser asked the one-shot sign-in listener, from the first line of its request.</summary>
public abstract record CallbackRequest
{
    private CallbackRequest()
    {
    }

    public sealed record Code(string Value, string State) : CallbackRequest;

    /// <summary>The callback without a code: the user cancelled on Home Assistant's login page.</summary>
    public sealed record Denied : CallbackRequest;

    /// <summary>Anything else, such as the browser asking for a favicon.</summary>
    public sealed record Other : CallbackRequest;

    public static CallbackRequest Parse(string raw)
    {
        var line = raw.Split("\r\n", 2)[0];
        var parts = line.Split(' ');
        if (parts.Length < 2 || parts[0] != "GET"
            || !Uri.TryCreate("http://127.0.0.1" + parts[1], UriKind.Absolute, out var uri) || uri.AbsolutePath != "/callback")
        {
            return new Other();
        }
        var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .GroupBy(p => Uri.UnescapeDataString(p[0]))
            .ToDictionary(g => g.Key, g => g.First().Length > 1 ? Uri.UnescapeDataString(g.First()[1].Replace('+', ' ')) : string.Empty);
        return query.TryGetValue("code", out var code) && code.Length > 0 && query.TryGetValue("state", out var state)
            ? new Code(code, state)
            : new Denied();
    }
}
