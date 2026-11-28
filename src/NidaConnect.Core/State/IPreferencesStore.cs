using NidaConnect.Core.Domain;

namespace NidaConnect.Core.State;

/// <summary>Persists settings and the last known prayer day, for offline starts. Setters save at once.</summary>
public interface IPreferencesStore
{
    AppSettings Settings { get; set; }

    StandaloneSettings Standalone { get; set; }

    /// <summary>The last prayer day fetched without Home Assistant.</summary>
    PrayerDay? LastStandaloneDay { get; set; }
}
