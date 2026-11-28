namespace NidaConnect.Core.Sounds;

/// <summary>The kinds of sound Nida plays. <see cref="SoundCategories.Id"/> gives Nida's own name.</summary>
public enum SoundCategory
{
    FajrAdhan,
    Adhan,
    PreAdhanJingle,
}

public static class SoundCategories
{
    public static IReadOnlyList<SoundCategory> All { get; } = [SoundCategory.FajrAdhan, SoundCategory.Adhan, SoundCategory.PreAdhanJingle];

    /// <summary>Nida's option suffix, such as "fajr_adhan".</summary>
    public static string Id(this SoundCategory category) => category switch
    {
        SoundCategory.FajrAdhan => "fajr_adhan",
        SoundCategory.Adhan => "adhan",
        SoundCategory.PreAdhanJingle => "pre_adhan_jingle",
        _ => throw new ArgumentOutOfRangeException(nameof(category)),
    };
}
