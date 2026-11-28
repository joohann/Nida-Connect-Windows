using NidaConnect.Core.Domain;
using NidaConnect.Core.Prayers;

namespace NidaConnect.Core.Curtain;

/// <summary>
/// Closes the prayer curtain once per prayer, in the first minute of its time, and opens it by itself
/// after <see cref="OpensAfter"/> so the PC never stays locked.
/// </summary>
public sealed class CurtainController
{
    public static readonly TimeSpan OpensAfter = TimeSpan.FromMinutes(20);

    /// <summary>The curtain only closes in the first minute of a prayer, not when the app starts later.</summary>
    public static readonly TimeSpan CloseWindow = TimeSpan.FromMinutes(1);

    /// <summary>How long the open shortcut must be held.</summary>
    public static readonly TimeSpan HoldTime = TimeSpan.FromSeconds(2);

    private DateTimeOffset? _handled;
    private bool _wasOn;

    /// <summary>The curtain while it is closed; null while it is open.</summary>
    public CurtainMoment? Current { get; private set; }

    /// <summary>Called every second. Returns true when the curtain opened or closed.</summary>
    public bool Tick(PrayerDay day, AppSettings settings, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var before = Current;
        if (Current is { } closed && now >= closed.OpensAt)
        {
            Current = null;
        }
        // Switching it off opens a closed curtain; a preview stays while it is off, as on the Mac.
        if (_wasOn && !settings.PrayerCurtain)
        {
            Current = null;
        }
        _wasOn = settings.PrayerCurtain;
        if (settings.PrayerCurtain && Current is null
            && PrayerClock.JustStarted(day, now, CloseWindow) is { } started && started.Time != _handled)
        {
            _handled = started.Time;
            Current = new CurtainMoment(started.Prayer, started.Time, started.Time + OpensAfter);
        }
        return before != Current;
    }

    /// <summary>Opens the curtain, for instance after the shortcut was held.</summary>
    public bool Open()
    {
        var wasClosed = Current is not null;
        Current = null;
        return wasClosed;
    }

    /// <summary>Closes the curtain at once for the upcoming prayer, to see what it looks like.</summary>
    public void Preview(Prayer prayer, DateTimeOffset now, TimeSpan duration) =>
        Current = new CurtainMoment(prayer, now, now + duration);
}
