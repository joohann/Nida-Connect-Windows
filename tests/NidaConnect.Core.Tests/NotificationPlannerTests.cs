using NidaConnect.Core.Domain;
using NidaConnect.Core.Notifications;

namespace NidaConnect.Core.Tests;

public class NotificationPlannerTests
{
    private readonly NotificationPlanner _planner = new(MemoryLanguageSource.English(), T.Time(), T.Calendar);

    [Fact]
    public void Plans_pre_adhan_and_adhan_for_every_prayer_still_ahead()
    {
        var plan = _planner.PrayerPlan(T.Day(), T.PreAdhan(), T.At(15, 0), new AppSettings());

        Assert.Equal(
            ["prayer.maghrib.pre1", "prayer.maghrib.pre2", "prayer.maghrib.adhan", "prayer.isha.pre1", "prayer.isha.pre2", "prayer.isha.adhan"],
            plan.Select(n => n.Id));
        var pre1 = plan[0];
        Assert.Equal("Maghrib in 25 min", pre1.Title);
        Assert.Equal("At 16:43", pre1.Body);
        Assert.Equal(T.At(16, 18), pre1.Date);
        Assert.Equal("Time for Maghrib", plan[2].Title);
    }

    [Fact]
    public void Leaves_out_reminders_that_already_passed()
    {
        var plan = _planner.PrayerPlan(T.Day(), T.PreAdhan(), T.At(16, 30), new AppSettings());

        Assert.Equal("prayer.maghrib.pre2", plan[0].Id);
    }

    [Fact]
    public void After_isha_plans_tomorrows_fajr()
    {
        var plan = _planner.PrayerPlan(T.Day(), T.PreAdhan(second: false), T.At(22, 0), new AppSettings());

        Assert.Equal(["prayer.fajr.pre1", "prayer.fajr.adhan"], plan.Select(n => n.Id));
        Assert.Equal(T.At(6, 41, date: T.Today.AddDays(1)), plan[1].Date);
    }

    [Fact]
    public void Follows_the_switches()
    {
        var settings = new AppSettings { NotifyPreAdhan1 = false, NotifyPreAdhan2 = false };

        var plan = _planner.PrayerPlan(T.Day(), T.PreAdhan(), T.At(15, 0), settings);

        Assert.All(plan, n => Assert.EndsWith(".adhan", n.Id, StringComparison.Ordinal));
    }

    [Fact]
    public void Every_planned_id_is_known()
    {
        var plan = _planner.PrayerPlan(T.Day(), T.PreAdhan(), T.At(0, 0), new AppSettings());

        Assert.Equal(15, plan.Count);
        Assert.All(plan, n => Assert.Contains(n.Id, NotificationPlanner.PrayerIds));
    }

    [Fact]
    public void Update_note_once_per_version()
    {
        Assert.NotNull(_planner.UpdateNote("1.1.0", new AppSettings(), notified: "1.0.0"));
        Assert.Null(_planner.UpdateNote("1.1.0", new AppSettings(), notified: "1.1.0"));
        Assert.Null(_planner.UpdateNote("1.1.0", new AppSettings { NotifyUpdate = false }, notified: null));
    }
}
