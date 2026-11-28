using NidaConnect.Core.Sounds;

namespace NidaConnect.Infrastructure.Sounds;

/// <summary>
/// The Nida sound library (&lt;base&gt;/adhan/manifest.json and &lt;base&gt;/jingles/manifest.json), the same catalog
/// the Nida integration uses.
/// </summary>
public sealed class NidaSoundCatalog(HttpClient http, Uri baseUrl) : ISoundCatalog
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private static readonly string[] Parts = ["adhan", "jingles"];

    public async Task<IReadOnlyList<CatalogSound>> LoadAsync(CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(baseUrl);
        var all = new List<CatalogSound>();
        foreach (var part in Parts)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);
            var url = new Uri($"{baseUrl.AbsoluteUri.TrimEnd('/')}/{part}/manifest.json");
            using var response = await http.GetAsync(url, timeout.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            all.AddRange(SoundCatalogParser.Parse(json, baseUrl.Host));
        }
        return all.Count > 0 ? all : throw new HttpRequestException("The sound library is empty.");
    }
}
