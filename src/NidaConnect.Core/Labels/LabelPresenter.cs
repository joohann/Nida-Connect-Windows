using NidaConnect.Core.Domain;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Prayers;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.Labels;

/// <summary>
/// Turns the prayer day and the settings into what the label and tray icon show, such as "☾ Asr 47:09".
/// Normally in the taskbar's colour, orange during pre-adhan 1, red during pre-adhan 2, and at the adhan a
/// gold label with the prayer's name that pulses with the system seconds. Pure logic.
/// </summary>
public sealed class LabelPresenter(PrayerClock clock, TimeFormatter time, ILocalizer l)
{
    public LabelState Present(LabelInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var settings = input.Settings;
        var colonVisible = ColonVisible(settings, input.Now);

        if (input.Signal is { } signal)
        {
            return new LabelState(true, l.T(signal.LocalizationKey()), LabelTone.Gold, settings.ShowsMoon,
                HideColons: false, Dimmed: !colonVisible);
        }

        var next = clock.Upcoming(input.Day, input.PreAdhan, input.Now);
        var tone = settings.ColorPreAdhan ? Tone(next?.Phase ?? CountdownPhase.Normal) : LabelTone.Normal;
        var text = Text(next, settings, input.Now);
        return new LabelState(settings.Style != LabelStyle.Icon, text, tone, settings.ShowsMoon,
            HideColons: !colonVisible, Dimmed: false);
    }

    /// <summary>The colon shows on even seconds of the system clock and hides on odd ones, when blinking is on.</summary>
    public static bool ColonVisible(AppSettings settings, DateTimeOffset now) =>
        !settings.BlinkColon || Math.Floor(now.ToUnixTimeMilliseconds() / 1000.0) % 2 == 0;

    private string Text(UpcomingPrayer? next, AppSettings settings, DateTimeOffset now)
    {
        if (next is null)
        {
            return l.T("bar.noData");
        }
        if (settings.Style == LabelStyle.Time)
        {
            return time.ShortTime(next.Time);
        }
        var countdown = CountdownFormatter.Label(next.Remaining(now), settings.ShowSeconds,
            secondsAlways: settings.Style == LabelStyle.Precise);
        // The icon style shows this text only as the tray tooltip, where the prayer's name helps.
        return settings.Style is LabelStyle.Named or LabelStyle.Precise or LabelStyle.Icon
            ? $"{l.T(next.Prayer.LocalizationKey())} {countdown}"
            : countdown;
    }

    private static LabelTone Tone(CountdownPhase phase) => phase switch
    {
        CountdownPhase.PreAdhan1 => LabelTone.PreAdhan1,
        CountdownPhase.PreAdhan2 => LabelTone.PreAdhan2,
        _ => LabelTone.Normal,
    };
}
