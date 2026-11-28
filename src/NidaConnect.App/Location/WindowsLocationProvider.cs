using System.Runtime.InteropServices;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Standalone;
using Windows.Devices.Geolocation;

namespace NidaConnect.App.Location;

/// <summary>
/// The PC's location from Windows. City-level accuracy is enough for prayer times. Windows asks the user the
/// first time; "Let desktop apps access your location" must be on in Settings, Privacy and security, Location.
/// </summary>
internal sealed class WindowsLocationProvider : ILocationProvider
{
    private const uint AccuracyMeters = 3000;
    private static readonly TimeSpan MaximumAge = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public async Task<LocationFix> CurrentAsync(CancellationToken cancellationToken)
    {
        try
        {
            var access = await Geolocator.RequestAccessAsync().AsTask(cancellationToken).ConfigureAwait(true);
            if (access != GeolocationAccessStatus.Allowed)
            {
                return new LocationFix(null, access == GeolocationAccessStatus.Denied ? LocationStatus.Denied : LocationStatus.Unknown);
            }
            var locator = new Geolocator { DesiredAccuracyInMeters = AccuracyMeters };
            var position = await locator.GetGeopositionAsync(MaximumAge, Timeout).AsTask(cancellationToken).ConfigureAwait(true);
            var point = position.Coordinate.Point.Position;
            return new LocationFix(new Coordinate(point.Latitude, point.Longitude), LocationStatus.Allowed);
        }
        catch (UnauthorizedAccessException)
        {
            return new LocationFix(null, LocationStatus.Denied);
        }
        catch (Exception e) when (e is COMException or TimeoutException or TaskCanceledException)
        {
            return new LocationFix(null, LocationStatus.Unknown);
        }
    }
}
