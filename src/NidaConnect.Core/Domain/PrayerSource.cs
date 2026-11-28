namespace NidaConnect.Core.Domain;

/// <summary>Where the prayer times come from.</summary>
public enum PrayerSource
{
    /// <summary>The Nida integration in Home Assistant.</summary>
    HomeAssistant,

    /// <summary>The app on its own, with times from Aladhan and sounds from the Nida library.</summary>
    Standalone,
}
