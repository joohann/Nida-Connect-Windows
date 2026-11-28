using NidaConnect.Core.Domain;
using NidaConnect.Core.Localization;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.Notifications;

/// <summary>Decides which notifications are due. Pure logic, no side effects.</summary>
public sealed class NotificationPlanner(ILocalizer l, TimeFormatter time, LocalCalendar calendar)
{
    public const string UpdateId = "update.available";

    private static readonly string[] Kinds = ["pre1", "pre2", "adhan"];

    /// <summary>Every id a prayer plan can use, so a new plan replaces the old one completely.</summary>
    public static IReadOnlyList<string> PrayerIds { get; } =
        [.. PrayerExtensions.All.SelectMany(p => Kinds.Select(k => Id(p, k)))];

    /// <summary>Reminders for every prayer still ahead today, plus tomorrow's Fajr (estimated) after Isha.</summary>
    public IReadOnlyList<PlannedNotification> PrayerPlan(PrayerDay day, PreAdhanSettings preAdhan, DateTimeOffset now, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(day);
        ArgumentNullException.ThrowIfNull(preAdhan);
        ArgumentNullException.ThrowIfNull(settings);

        var upcoming = day.Ordered().Where(t => t.Time > now).ToList();
        if (upcoming.Count == 0 && day.TimeOf(Prayer.Fajr) is { } fajr)
        {
            upcoming.Add((Prayer.Fajr, calendar.AddDays(fajr, 1)));
        }

        var plan = new List<PlannedNotification>();
        foreach (var (prayer, date) in upcoming)
        {
            var name = l.T(prayer.LocalizationKey());
            var at = l.T("notify.at", time.ShortTime(date));
            if (settings.NotifyPreAdhan1 && preAdhan.First(prayer) is { } first)
            {
                plan.Add(Note(prayer, "pre1", l.T("notify.soon.title", name, first), at, date, first));
            }
            if (settings.NotifyPreAdhan2 && preAdhan.Second(prayer) is { } second)
            {
                plan.Add(Note(prayer, "pre2", l.T("notify.soon.title", name, second), at, date, second));
            }
            if (settings.NotifyAtPrayer)
            {
                plan.Add(Note(prayer, "adhan", l.T("notify.now.title", name), at, date, 0));
            }
        }
        return [.. plan.Where(n => (n.Date ?? now) > now)];
    }

    /// <summary>One notification per new version, only when update checks and their notification are on.</summary>
    public PlannedNotification? UpdateNote(string version, AppSettings settings, string? notified)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.CheckForUpdates || !settings.NotifyUpdate || version == notified)
        {
            return null;
        }
        return new PlannedNotification(UpdateId, l.T("notify.update.title", version), l.T("notify.update.body"), null);
    }

    private static string Id(Prayer prayer, string kind) => $"prayer.{prayer.Id()}.{kind}";

    private static PlannedNotification Note(Prayer prayer, string kind, string title, string body, DateTimeOffset date, int minutesBefore) =>
        new(Id(prayer, kind), title, body, date - TimeSpan.FromMinutes(minutesBefore));
}
