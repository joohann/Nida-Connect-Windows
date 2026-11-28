using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Notifications;
using NidaConnect.Core.State;

namespace NidaConnect.Core.Tests;

public class NotificationSchedulerTests
{
    private readonly List<PlannedNotification> _shown = [];
    private AppSettings _settings = new();

    private NotificationScheduler Scheduler() => new(
        new NotificationPlanner(MemoryLanguageSource.English(), T.Time(), T.Calendar),
        new State(this), new Notifier(_shown), NullLog.Instance);

    private static void Run(NotificationScheduler scheduler, DateTimeOffset from, DateTimeOffset to)
    {
        for (var t = from; t <= to; t = t.AddSeconds(1))
        {
            scheduler.OnSecond(t);
        }
    }

    [Fact]
    public void Shows_each_reminder_once_on_its_second()
    {
        var scheduler = Scheduler();

        Run(scheduler, T.At(13, 55, 58), T.At(13, 56, 2));
        Assert.Equal(["prayer.asr.pre1"], _shown.Select(n => n.Id));
        Assert.Equal("Asr in 25 min", _shown[0].Title);

        Run(scheduler, T.At(14, 10, 58), T.At(14, 21, 1));
        Assert.Equal(["prayer.asr.pre1", "prayer.asr.pre2", "prayer.asr.adhan"], _shown.Select(n => n.Id));
    }

    [Fact]
    public void Skips_what_was_missed_during_sleep()
    {
        var scheduler = Scheduler();
        scheduler.OnSecond(T.At(13, 0));

        scheduler.OnSecond(T.At(14, 30));

        Assert.Empty(_shown);
    }

    [Fact]
    public void Follows_the_switches()
    {
        _settings = new AppSettings { NotifyPreAdhan1 = false, NotifyPreAdhan2 = false };
        var scheduler = Scheduler();

        Run(scheduler, T.At(13, 55, 58), T.At(14, 21, 1));

        Assert.Equal(["prayer.asr.adhan"], _shown.Select(n => n.Id));
    }

    [Fact]
    public void Nothing_without_times()
    {
        var scheduler = Scheduler();
        _day = PrayerDay.Empty;

        Run(scheduler, T.At(14, 20, 58), T.At(14, 21, 2));

        Assert.Empty(_shown);
    }

    private PrayerDay _day = T.Day();

    private sealed class State(NotificationSchedulerTests test) : IPrayerState
    {
        public PrayerDay Day => test._day;

        public PreAdhanSettings PreAdhan => T.PreAdhan();

        public AppSettings Settings => test._settings;
    }

    private sealed class Notifier(List<PlannedNotification> shown) : INotifier
    {
        public void Show(PlannedNotification notification) => shown.Add(notification);
    }
}
