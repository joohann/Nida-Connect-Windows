namespace NidaConnect.Core.Sounds;

/// <summary>What a sound in the Nida library is for.</summary>
public enum CatalogSoundKind
{
    Day,
    Fajr,
    Jingle,
}

/// <summary>One sound in the Nida sound library on the web. Value object.</summary>
public sealed record CatalogSound(string Id, string Label, CatalogSoundKind Kind, Uri Url, string Sha256)
{
    /// <summary>The kind of sound each category takes.</summary>
    public static CatalogSoundKind KindFor(SoundCategory category) => category switch
    {
        SoundCategory.Adhan => CatalogSoundKind.Day,
        SoundCategory.FajrAdhan => CatalogSoundKind.Fajr,
        SoundCategory.PreAdhanJingle => CatalogSoundKind.Jingle,
        _ => throw new ArgumentOutOfRangeException(nameof(category)),
    };

    /// <summary>Where a library sound is kept, relative to the sounds folder.</summary>
    public static string File(string id) => $"catalog/{id}.mp3";

    /// <summary>Ids become file names: only lower-case letters, digits, "_" and "-".</summary>
    public static bool IsSafeId(string id) =>
        !string.IsNullOrEmpty(id) && id.Length < 128 && id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-');

    /// <summary>The Fajr version of a day adhan, by the library's naming (adhan_day_x, adhan_fajr_x).</summary>
    public string FajrId => Id.Replace("adhan_day_", "adhan_fajr_", StringComparison.Ordinal);
}
