namespace NidaConnect.Core.Domain;

/// <summary>All user settings, as one value object. Defaults match the macOS app.</summary>
public sealed record AppSettings
{
    public static IReadOnlyList<int> PrayerSignalChoices { get; } = [1, 5, 10, 15];

    public PrayerSource Source { get; init; } = PrayerSource.HomeAssistant;

    // Label
    /// <summary>
    /// Only the moon in the notification area by default: Windows 11 offers apps no room for text in the taskbar
    /// (the macOS app shows text in the menu bar). The countdown is in the moon's tooltip and in the panel.
    /// </summary>
    public LabelStyle Style { get; init; } = LabelStyle.Icon;

    /// <summary>A moon before the name; only with the name styles.</summary>
    public bool ShowMoon { get; init; }

    /// <summary>Minutes and seconds under an hour, for the compact and named styles.</summary>
    public bool ShowSeconds { get; init; } = true;

    public bool ColorPreAdhan { get; init; } = true;

    /// <summary>The colon blinks with the system clock, so you can see the app is running.</summary>
    public bool BlinkColon { get; init; } = true;

    /// <summary>At the adhan the label becomes gold with the prayer's name, for a few minutes.</summary>
    public bool PrayerSignal { get; init; } = true;

    public int PrayerSignalMinutes { get; init; } = 5;

    /// <summary>At the adhan a dark curtain closes over every screen.</summary>
    public bool PrayerCurtain { get; init; }

    // Sound
    public PlaybackMode Playback { get; init; } = PlaybackMode.Away;

    /// <summary>Pause other media while the pre-adhan or the adhan plays, and resume it after.</summary>
    public bool PauseMedia { get; init; } = true;

    // Notifications
    public bool NotifyPreAdhan1 { get; init; } = true;

    public bool NotifyPreAdhan2 { get; init; } = true;

    public bool NotifyAtPrayer { get; init; } = true;

    // Updates
    public bool CheckForUpdates { get; init; } = true;

    public bool NotifyUpdate { get; init; } = true;

    /// <summary>The moon shows only with the name styles.</summary>
    public bool ShowsMoon => ShowMoon && Style is LabelStyle.Named or LabelStyle.Precise;

    public bool WantsNotifications =>
        NotifyPreAdhan1 || NotifyPreAdhan2 || NotifyAtPrayer || (CheckForUpdates && NotifyUpdate);
}
