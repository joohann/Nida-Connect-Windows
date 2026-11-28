using NidaConnect.Core.Domain;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Prayers;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.Panel;

/// <summary>Turns the prayer day into what the panel shows: the next prayer, today's times and the hijri date. Pure logic.</summary>
public sealed class PanelPresenter(PrayerClock clock, TimeFormatter time, HijriFormatter hijri, ILocalizer l)
{
    public PanelState Present(PrayerDay day, PreAdhanSettings preAdhan, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(day);
        var next = clock.Upcoming(day, preAdhan, now);
        var rows = day.Ordered()
            .Select(t => new PanelRow(
                l.T(t.Prayer.LocalizationKey()),
                time.ShortTime(t.Time),
                IsNext: next is { IsEstimate: false } && next.Prayer == t.Prayer,
                IsPast: t.Time <= now))
            .ToList();
        var hijriText = day.Hijri is { } h ? hijri.Format(h) : null;

        if (next is null)
        {
            return new PanelState(l.T("prayer.waiting"), string.Empty, null, null, rows, hijriText);
        }
        return new PanelState(
            l.T("prayer.at", l.T(next.Prayer.LocalizationKey()), time.ShortTime(next.Time)),
            CountdownFormatter.Full(next.Remaining(now)),
            next.Progress(now),
            next.IsEstimate ? l.T("prayer.estimate") : null,
            rows,
            hijriText);
    }
}
