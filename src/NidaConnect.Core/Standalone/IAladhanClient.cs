using NidaConnect.Core.Domain;

namespace NidaConnect.Core.Standalone;

/// <summary>Prayer times for any place, calculated the way Nida does it.</summary>
public interface IAladhanClient
{
    /// <exception cref="PrayerTimesUnavailableException">The times could not be fetched or read.</exception>
    Task<PrayerDay> DayAsync(DateOnly day, Coordinate place, int method, CancellationToken cancellationToken);
}
