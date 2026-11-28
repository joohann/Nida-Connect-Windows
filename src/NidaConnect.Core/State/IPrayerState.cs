using NidaConnect.Core.Domain;

namespace NidaConnect.Core.State;

/// <summary>The current prayer data and settings the UI reads. The coordinator implements it.</summary>
public interface IPrayerState
{
    PrayerDay Day { get; }

    PreAdhanSettings PreAdhan { get; }

    AppSettings Settings { get; }
}

/// <summary>Fixed state, used until a prayer source is connected.</summary>
public sealed class FixedPrayerState(PrayerDay day, PreAdhanSettings preAdhan, AppSettings settings) : IPrayerState
{
    public PrayerDay Day { get; } = day;

    public PreAdhanSettings PreAdhan { get; } = preAdhan;

    public AppSettings Settings { get; } = settings;
}
