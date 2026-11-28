using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.State;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.Notifications;

/// <summary>
/// Shows the pre-adhan and adhan notifications at their moment. The app runs in the notification area all day,
/// so it shows each one on the second it is due instead of handing a schedule to Windows; a plan that changes
/// (new times from Nida, other settings) needs no cancelling. After a long gap, such as sleep, missed
/// notifications are dropped rather than shown late.
/// </summary>
public sealed class NotificationScheduler(NotificationPlanner planner, IPrayerState state, INotifier notifier, ILog log) : ISecondListener
{
    /// <summary>Longer gaps between ticks (sleep, a frozen app) skip notifications instead of showing them late.</summary>
    public static readonly TimeSpan MaxLateness = TimeSpan.FromMinutes(1);

    private readonly HashSet<(string Id, DateTimeOffset Date)> _shown = [];
    private DateTimeOffset? _last;

    public void OnSecond(DateTimeOffset now)
    {
        var last = _last;
        _last = now;
        if (last is not { } previous || now <= previous || now - previous > MaxLateness)
        {
            return;
        }
        // Everything still ahead at the previous tick that is due by now.
        foreach (var note in planner.PrayerPlan(state.Day, state.PreAdhan, previous, state.Settings))
        {
            if (note.Date is { } date && date <= now && _shown.Add((note.Id, date)))
            {
                log.Info($"notification: {note.Id}");
                notifier.Show(note);
            }
        }
        _shown.RemoveWhere(s => now - s.Date > TimeSpan.FromDays(1));
    }
}
