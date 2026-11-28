using NidaConnect.Core.Domain;
using NidaConnect.Core.Sounds;

namespace NidaConnect.Core.Tests;

public class PlaybackPolicyTests
{
    [Theory]
    [InlineData(PlaybackMode.Away, RouteKind.Home, false, false)]
    [InlineData(PlaybackMode.Away, RouteKind.NabuCasa, false, true)]
    [InlineData(PlaybackMode.Away, RouteKind.External, true, false)]  // external address, but at home
    [InlineData(PlaybackMode.Home, RouteKind.Home, false, true)]
    [InlineData(PlaybackMode.Home, RouteKind.External, false, false)]
    [InlineData(PlaybackMode.Always, RouteKind.NabuCasa, false, true)]
    [InlineData(PlaybackMode.Off, RouteKind.NabuCasa, false, false)]
    public void Home_assistant_modes(PlaybackMode mode, RouteKind route, bool onHomeNetwork, bool expected)
    {
        Assert.Equal(expected, PlaybackPolicy.PlaysHere(new AppSettings { Playback = mode }, route, onHomeNetwork, standalonePlays: false));
    }

    [Fact]
    public void Not_connected_counts_as_at_home()
    {
        Assert.False(PlaybackPolicy.PlaysHere(new AppSettings { Playback = PlaybackMode.Away }, null, false, false));
        Assert.True(PlaybackPolicy.PlaysHere(new AppSettings { Playback = PlaybackMode.Home }, null, false, false));
    }

    [Fact]
    public void Standalone_follows_its_own_switch()
    {
        var standalone = new AppSettings { Source = PrayerSource.Standalone, Playback = PlaybackMode.Off };

        Assert.True(PlaybackPolicy.PlaysHere(standalone, null, false, standalonePlays: true));
        Assert.False(PlaybackPolicy.PlaysHere(standalone, null, false, standalonePlays: false));
    }
}
