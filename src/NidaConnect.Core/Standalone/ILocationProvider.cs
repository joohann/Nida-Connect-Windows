using NidaConnect.Core.Domain;

namespace NidaConnect.Core.Standalone;

public enum LocationStatus
{
    /// <summary>Not asked yet, or Windows has not answered.</summary>
    Unknown,
    Allowed,

    /// <summary>Location is off for this app, or for desktop apps, in Windows Settings.</summary>
    Denied,
}

/// <summary>The PC's location at one moment. <see cref="Place"/> is null when it is not known.</summary>
public sealed record LocationFix(Coordinate? Place, LocationStatus Status);

/// <summary>Where the PC is. The services only talk to this interface.</summary>
public interface ILocationProvider
{
    Task<LocationFix> CurrentAsync(CancellationToken cancellationToken);
}
