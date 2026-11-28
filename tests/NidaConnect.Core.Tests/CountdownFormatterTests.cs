using NidaConnect.Core.Prayers;

namespace NidaConnect.Core.Tests;

public class CountdownFormatterTests
{
    [Theory]
    [InlineData(2829, true, false, "47:09")]      // under an hour with seconds
    [InlineData(2829, false, false, "00:48")]     // without seconds, minutes rounded up
    [InlineData(8045, true, false, "02:15")]      // an hour or more: hours and minutes
    [InlineData(8045, true, true, "02:14:05")]    // precise: always seconds
    [InlineData(2829, false, true, "47:09")]
    [InlineData(1, false, false, "00:01")]        // never 00:00 before the adhan
    [InlineData(0, true, false, "00:00")]
    public void Label(int seconds, bool showSeconds, bool secondsAlways, string expected)
    {
        Assert.Equal(expected, CountdownFormatter.Label(TimeSpan.FromSeconds(seconds), showSeconds, secondsAlways));
    }

    [Theory]
    [InlineData(2829, "00:47:09")]
    [InlineData(36000, "10:00:00")]
    public void Full(int seconds, string expected)
    {
        Assert.Equal(expected, CountdownFormatter.Full(TimeSpan.FromSeconds(seconds)));
    }
}
