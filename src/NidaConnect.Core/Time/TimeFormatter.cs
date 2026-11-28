using System.Globalization;

namespace NidaConnect.Core.Time;

/// <summary>Shows clock times in the user's regional format (Windows region settings), in the local time zone.</summary>
public sealed class TimeFormatter(LocalCalendar calendar, CultureInfo regionCulture)
{
    public string ShortTime(DateTimeOffset instant) => calendar.ToLocal(instant).ToString("t", regionCulture);
}
