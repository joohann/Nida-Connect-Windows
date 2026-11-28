using NidaConnect.Core.Domain;
using NidaConnect.Core.Standalone;

namespace NidaConnect.Core.Tests;

public class AladhanParserTests
{
    private static readonly DateOnly Date = new(2026, 11, 22);

    private static string Fixture() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "aladhan-mecca-2026-11-22.json"));

    [Fact]
    public void Reads_the_five_times_in_the_places_own_time_zone()
    {
        var day = AladhanParser.Parse(Fixture(), Date);

        var riyadh = TimeSpan.FromHours(3);
        Assert.Equal(new DateTimeOffset(2026, 11, 22, 5, 18, 0, riyadh), day.TimeOf(Prayer.Fajr));
        Assert.Equal(new DateTimeOffset(2026, 11, 22, 12, 7, 0, riyadh), day.TimeOf(Prayer.Dhuhr));
        Assert.Equal(new DateTimeOffset(2026, 11, 22, 15, 16, 0, riyadh), day.TimeOf(Prayer.Asr));
        Assert.Equal(new DateTimeOffset(2026, 11, 22, 17, 37, 0, riyadh), day.TimeOf(Prayer.Maghrib));
        Assert.Equal(new DateTimeOffset(2026, 11, 22, 18, 51, 0, riyadh), day.TimeOf(Prayer.Isha));
    }

    [Fact]
    public void Reads_the_hijri_date()
    {
        Assert.Equal(new HijriDate(12, 6, 1448, null), AladhanParser.Parse(Fixture(), Date).Hijri);
    }

    [Fact]
    public void Accepts_times_with_a_zone_suffix()
    {
        var json = Fixture().Replace("\"05:18\"", "\"05:18 (AST)\"", StringComparison.Ordinal);

        Assert.Equal(5, AladhanParser.Parse(json, Date).TimeOf(Prayer.Fajr)!.Value.Hour);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"code\":500}")]
    [InlineData("{\"data\":{\"timings\":{\"Fajr\":\"05:18\"}}}")]
    public void Rejects_anything_but_a_complete_day(string json)
    {
        Assert.Throws<PrayerTimesUnavailableException>(() => AladhanParser.Parse(json, Date));
    }
}
