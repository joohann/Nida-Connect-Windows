using NidaConnect.Core.Domain;

namespace NidaConnect.Core.Tests;

public class CoordinateTests
{
    [Fact]
    public void Distance_between_amsterdam_and_utrecht_is_about_35_km()
    {
        var amsterdam = new Coordinate(52.3676, 4.9041);
        var utrecht = new Coordinate(52.0907, 5.1214);

        Assert.InRange(amsterdam.DistanceKm(utrecht), 33, 36);
        Assert.Equal(0, amsterdam.DistanceKm(amsterdam), 6);
    }

    [Fact]
    public void Rounds_to_two_decimals_before_it_leaves_the_pc()
    {
        Assert.Equal(new Coordinate(52.37, 4.9), new Coordinate(52.3676, 4.9041).Rounded);
    }
}
