namespace NidaConnect.Core.Domain;

/// <summary>A place on earth. Value object.</summary>
public readonly record struct Coordinate(double Latitude, double Longitude)
{
    private const double EarthRadiusKm = 6371.0;

    /// <summary>Rounded to two decimals (about 1 km): precise enough for prayer times, no more than needed.</summary>
    public Coordinate Rounded => new(Math.Round(Latitude, 2), Math.Round(Longitude, 2));

    /// <summary>Great-circle distance in kilometres (haversine).</summary>
    public double DistanceKm(Coordinate other)
    {
        static double Rad(double degrees) => degrees * Math.PI / 180;
        var dLat = Rad(other.Latitude - Latitude);
        var dLon = Rad(other.Longitude - Longitude);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(Rad(Latitude)) * Math.Cos(Rad(other.Latitude)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}
