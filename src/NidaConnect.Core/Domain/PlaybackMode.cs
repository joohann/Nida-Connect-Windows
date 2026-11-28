namespace NidaConnect.Core.Domain;

/// <summary>When this PC plays the pre-adhan and adhan itself.</summary>
public enum PlaybackMode
{
    /// <summary>Only away from home: at home Home Assistant plays.</summary>
    Away,
    Always,

    /// <summary>Only at home, on the same network as Home Assistant.</summary>
    Home,
    Off,
}
