using NidaConnect.Core.Standalone;

namespace NidaConnect.Core.Tests;

public class PlaceSearchTests
{
    [Fact]
    public void Reads_places_with_their_region_and_country()
    {
        var places = OpenMeteoPlaceParser.Parse("""
            { "results": [
              { "name": "Utrecht", "admin1": "Utrecht", "country": "Nederland", "latitude": 52.09083, "longitude": 5.12222 },
              { "name": "Utrecht", "admin1": "KwaZoeloe-Natal", "country": "Zuid-Afrika", "latitude": -27.65862, "longitude": 30.32166 }
            ] }
            """);

        Assert.Equal(2, places.Count);
        Assert.Equal("Utrecht", places[0].Place.Name);
        Assert.Equal("Nederland", places[0].Detail);
        Assert.Equal("KwaZoeloe-Natal · Zuid-Afrika", places[1].Detail);
        Assert.Equal(52.09083, places[0].Place.Coordinate.Latitude, 5);
    }

    [Fact]
    public void Skips_places_without_a_name_or_a_proper_position()
    {
        var places = OpenMeteoPlaceParser.Parse("""
            { "results": [
              { "name": "", "latitude": 1, "longitude": 1 },
              { "name": "Nowhere", "latitude": 95, "longitude": 1 },
              { "name": "Halfway", "latitude": 10 },
              { "name": "Mecca", "country": "Saudi Arabia", "latitude": 21.42, "longitude": 39.83 }
            ] }
            """);

        Assert.Equal(["Mecca"], places.Select(p => p.Place.Name));
    }

    [Fact]
    public void No_results_or_a_broken_answer_give_no_places()
    {
        Assert.Empty(OpenMeteoPlaceParser.Parse("""{ "generationtime_ms": 0.5 }"""));
        Assert.Empty(OpenMeteoPlaceParser.Parse("not json"));
    }
}
