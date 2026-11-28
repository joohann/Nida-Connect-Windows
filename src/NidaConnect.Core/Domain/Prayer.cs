namespace NidaConnect.Core.Domain;

/// <summary>The five daily prayers, in order. Names match Nida's entity suffixes in lower case.</summary>
public enum Prayer
{
    Fajr,
    Dhuhr,
    Asr,
    Maghrib,
    Isha,
}

public static class PrayerExtensions
{
    /// <summary>All prayers in the order of the day.</summary>
    public static IReadOnlyList<Prayer> All { get; } = [Prayer.Fajr, Prayer.Dhuhr, Prayer.Asr, Prayer.Maghrib, Prayer.Isha];

    /// <summary>The lower-case id Nida uses, such as "fajr".</summary>
    public static string Id(this Prayer prayer) => prayer.ToString().ToLowerInvariant();

    /// <summary>The language file key for the prayer's name.</summary>
    public static string LocalizationKey(this Prayer prayer) => $"prayer.{prayer.Id()}";
}
