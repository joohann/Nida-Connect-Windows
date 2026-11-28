namespace NidaConnect.Core.Standalone;

/// <summary>Why the times without Home Assistant are, or are not, there.</summary>
public enum StandaloneStatus
{
    /// <summary>Fetching for the first time.</summary>
    Waiting,

    /// <summary>Today's times are there.</summary>
    Ready,

    /// <summary>No fixed place and the location is off for this app.</summary>
    LocationDenied,

    /// <summary>No fixed place and Windows has not given a location yet.</summary>
    NoLocation,

    /// <summary>Aladhan could not be reached; trying again.</summary>
    Unavailable,
}
