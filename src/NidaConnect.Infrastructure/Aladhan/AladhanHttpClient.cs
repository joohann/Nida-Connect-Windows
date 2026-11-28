using System.Globalization;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Standalone;

namespace NidaConnect.Infrastructure.Aladhan;

/// <summary>
/// Prayer times from Aladhan (<c>/timings/&lt;dd-MM-yyyy&gt;?latitude=&amp;longitude=&amp;method=</c>), the same
/// calculation Nida uses. Only the rounded place is sent.
/// </summary>
public sealed class AladhanHttpClient(HttpClient http, Uri baseUrl) : IAladhanClient
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public async Task<PrayerDay> DayAsync(DateOnly day, Coordinate place, int method, CancellationToken cancellationToken)
    {
        var p = place.Rounded;
        var url = string.Create(CultureInfo.InvariantCulture,
            $"{baseUrl.AbsoluteUri.TrimEnd('/')}/timings/{day:dd-MM-yyyy}?latitude={p.Latitude}&longitude={p.Longitude}&method={method}");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            using var response = await http.GetAsync(new Uri(url), timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new PrayerTimesUnavailableException($"Aladhan answered {(int)response.StatusCode}.");
            }
            var json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            return AladhanParser.Parse(json, day);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new PrayerTimesUnavailableException("Aladhan could not be reached.", e);
        }
    }
}
