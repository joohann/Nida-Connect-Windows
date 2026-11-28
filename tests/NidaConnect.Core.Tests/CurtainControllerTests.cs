using NidaConnect.Core.Curtain;
using NidaConnect.Core.Domain;

namespace NidaConnect.Core.Tests;

public class CurtainControllerTests
{
    private readonly CurtainController _curtain = new();
    private readonly AppSettings _on = new() { PrayerCurtain = true };

    [Fact]
    public void Closes_in_the_first_minute_of_a_prayer()
    {
        Assert.True(_curtain.Tick(T.Day(), _on, T.At(14, 21, 1)));
        Assert.Equal(new CurtainMoment(Prayer.Asr, T.At(14, 21), T.At(14, 41)), _curtain.Current);
    }

    [Fact]
    public void Does_not_close_when_the_app_starts_later()
    {
        Assert.False(_curtain.Tick(T.Day(), _on, T.At(14, 22, 30)));
        Assert.Null(_curtain.Current);
    }

    [Fact]
    public void Closes_once_per_prayer_even_after_it_was_opened()
    {
        _curtain.Tick(T.Day(), _on, T.At(14, 21, 1));
        Assert.True(_curtain.Open());

        Assert.False(_curtain.Tick(T.Day(), _on, T.At(14, 21, 30)));
        Assert.Null(_curtain.Current);
    }

    [Fact]
    public void Opens_by_itself_after_twenty_minutes()
    {
        _curtain.Tick(T.Day(), _on, T.At(14, 21, 1));

        Assert.False(_curtain.Tick(T.Day(), _on, T.At(14, 40, 59)));
        Assert.True(_curtain.Tick(T.Day(), _on, T.At(14, 41)));
        Assert.Null(_curtain.Current);
    }

    [Fact]
    public void A_preview_shows_even_when_the_curtain_is_off()
    {
        _curtain.Preview(Prayer.Asr, T.At(13, 0), TimeSpan.FromSeconds(15));

        Assert.False(_curtain.Tick(T.Day(), new AppSettings(), T.At(13, 0, 1)));
        Assert.NotNull(_curtain.Current);
        Assert.True(_curtain.Tick(T.Day(), new AppSettings(), T.At(13, 0, 15)));
        Assert.Null(_curtain.Current);
    }

    [Fact]
    public void Switching_it_off_opens_it_and_keeps_it_open()
    {
        _curtain.Tick(T.Day(), _on, T.At(14, 21, 1));

        Assert.True(_curtain.Tick(T.Day(), new AppSettings(), T.At(14, 21, 2)));
        Assert.Null(_curtain.Current);
        Assert.False(_curtain.Tick(T.Day(), new AppSettings(), T.At(16, 43, 1)));
    }
}
