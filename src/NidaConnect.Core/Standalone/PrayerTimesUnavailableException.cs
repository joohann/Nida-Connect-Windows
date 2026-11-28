namespace NidaConnect.Core.Standalone;

/// <summary>Prayer times could not be fetched or read: no network, a server error or an unexpected answer.</summary>
public sealed class PrayerTimesUnavailableException : Exception
{
    public PrayerTimesUnavailableException()
    {
    }

    public PrayerTimesUnavailableException(string message)
        : base(message)
    {
    }

    public PrayerTimesUnavailableException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
