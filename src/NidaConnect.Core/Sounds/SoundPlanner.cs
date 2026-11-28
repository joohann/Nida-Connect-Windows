using NidaConnect.Core.Domain;
using NidaConnect.Core.Time;

namespace NidaConnect.Core.Sounds;

/// <summary>Decides which sound is due between two ticks. Pure logic.</summary>
public sealed class SoundPlanner(LocalCalendar calendar)
{
    /// <summary>Longer gaps (sleep, a frozen app) skip sounds instead of playing them late.</summary>
    public static readonly TimeSpan MaxLateness = TimeSpan.FromSeconds(30);

    public PlannedSound? Due(DateTimeOffset last, DateTimeOffset now, PrayerDay day, PreAdhanSettings preAdhan, NidaAudioSettings audio)
    {
        ArgumentNullException.ThrowIfNull(day);
        ArgumentNullException.ThrowIfNull(preAdhan);
        ArgumentNullException.ThrowIfNull(audio);
        if (now <= last || now - last > MaxLateness || audio.GuestModeActive(now))
        {
            return null;
        }

        var times = day.Ordered().ToList();
        if (day.TimeOf(Prayer.Fajr) is { } fajr)
        {
            times.Add((Prayer.Fajr, calendar.AddDays(fajr, 1)));
        }

        bool InWindow(DateTimeOffset d) => d > last && d <= now;

        foreach (var (prayer, date) in times)
        {
            if (!audio.AdhanDisabled.Contains(prayer) && InWindow(date))
            {
                var category = NidaAudioSettings.CategoryFor(prayer);
                return new PlannedSound(prayer, SoundKind.Adhan, audio.File(category), audio.Volume(category));
            }
            if (!audio.PreAdhanAudio)
            {
                continue;
            }
            foreach (var minutes in new[] { preAdhan.First(prayer), preAdhan.Second(prayer) }.OfType<int>())
            {
                if (InWindow(date - TimeSpan.FromMinutes(minutes)))
                {
                    return new PlannedSound(prayer, SoundKind.PreAdhan, audio.File(SoundCategory.PreAdhanJingle),
                        audio.Volume(SoundCategory.PreAdhanJingle));
                }
            }
        }
        return null;
    }
}
