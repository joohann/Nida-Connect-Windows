using NidaConnect.Core.Standalone;

namespace NidaConnect.Infrastructure.Places;

/// <summary>
/// Finds places by name with Open-Meteo's geocoding API, which needs no key. Only the typed name and the app's
/// language are sent, never the PC's location.
/// </summary>
public sealed class OpenMeteoPlaceSearch(HttpClient http, Uri searchUrl) : IPlaceSearch
{
    private const int MaxResults = 10;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public async Task<IReadOnlyList<FoundPlace>> SearchAsync(string query, string language, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(searchUrl);
        var name = (query ?? string.Empty).Trim();
        if (name.Length < 2)
        {
            return [];
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        var url = new Uri($"{searchUrl.AbsoluteUri}?name={Uri.EscapeDataString(name)}&count={MaxResults}"
            + $"&language={Uri.EscapeDataString(language)}&format=json");
        using var response = await http.GetAsync(url, timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return OpenMeteoPlaceParser.Parse(await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false));
    }
}
