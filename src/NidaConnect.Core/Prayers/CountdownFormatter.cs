using System.Globalization;

namespace NidaConnect.Core.Prayers;

/// <summary>Formats countdowns, always with leading zeros.</summary>
public static class CountdownFormatter
{
    /// <summary>
    /// The label countdown. One hour or more: "02:14" (hours:minutes), or "02:14:05" with
    /// <paramref name="secondsAlways"/>. Under an hour: "47:09" (minutes:seconds), or "00:47"
    /// (hours:minutes) without seconds.
    /// </summary>
    public static string Label(TimeSpan remaining, bool showSeconds, bool secondsAlways = false)
    {
        var total = (long)Math.Floor(remaining.TotalSeconds);
        if (secondsAlways && total >= 3600)
        {
            return Full(remaining);
        }
        if (total >= 3600 || !(showSeconds || secondsAlways))
        {
            // Round minutes up so the label never shows "00:00" before the adhan.
            var minutes = (long)Math.Ceiling(remaining.TotalSeconds / 60);
            return Pair(minutes / 60, minutes % 60);
        }
        return Pair(total / 60, total % 60);
    }

    /// <summary>The panel countdown: always "HH:MM:SS".</summary>
    public static string Full(TimeSpan remaining)
    {
        var total = (long)Math.Floor(remaining.TotalSeconds);
        return string.Create(CultureInfo.InvariantCulture, $"{total / 3600:00}:{total / 60 % 60:00}:{total % 60:00}");
    }

    private static string Pair(long a, long b) => string.Create(CultureInfo.InvariantCulture, $"{a:00}:{b:00}");
}
