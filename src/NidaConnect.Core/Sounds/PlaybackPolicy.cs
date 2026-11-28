using NidaConnect.Core.Domain;

namespace NidaConnect.Core.Sounds;

/// <summary>Decides whether this PC plays the sounds itself right now. Pure logic.</summary>
public static class PlaybackPolicy
{
    /// <param name="route">The connection's route, or null when not connected.</param>
    /// <param name="onHomeNetwork">True when this Home Assistant announces itself on the PC's network.</param>
    /// <param name="standalonePlays">The "play sounds" switch when running without Home Assistant.</param>
    public static bool PlaysHere(AppSettings settings, RouteKind? route, bool onHomeNetwork, bool standalonePlays)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Source == PrayerSource.Standalone)
        {
            return standalonePlays;
        }
        var awayFromHome = IsAwayFromHome(route, onHomeNetwork);
        return settings.Playback switch
        {
            PlaybackMode.Off => false,
            PlaybackMode.Always => true,
            PlaybackMode.Away => awayFromHome,
            PlaybackMode.Home => !awayFromHome,
            _ => false,
        };
    }

    /// <summary>Away from home: connected over Nabu Casa or the external address, and Home Assistant is not on this network.</summary>
    public static bool IsAwayFromHome(RouteKind? route, bool onHomeNetwork) =>
        route is RouteKind.NabuCasa or RouteKind.External && !onHomeNetwork;
}
