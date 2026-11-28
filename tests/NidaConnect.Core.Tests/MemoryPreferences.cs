using NidaConnect.Core.Domain;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.State;

namespace NidaConnect.Core.Tests;

internal sealed class MemoryPreferences : IPreferencesStore
{
    public AppSettings Settings { get; set; } = new();

    public StandaloneSettings Standalone { get; set; } = new();

    public PrayerDay? LastStandaloneDay { get; set; }

    public string? ServerAddress { get; set; }

    public HaEndpoints? Endpoints { get; set; }

    public PrayerDay? LastNidaDay { get; set; }

    public PreAdhanSettings? LastNidaPreAdhan { get; set; }

    public bool SetupDone { get; set; }
}
