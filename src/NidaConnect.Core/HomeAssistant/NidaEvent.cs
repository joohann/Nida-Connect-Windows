using NidaConnect.Core.Domain;
using NidaConnect.Core.Sounds;

namespace NidaConnect.Core.HomeAssistant;

/// <summary>What the Home Assistant source reports, already turned into domain values.</summary>
public abstract record NidaEvent
{
    private NidaEvent()
    {
    }

    public sealed record State(ConnectionState Value) : NidaEvent;

    public sealed record Day(PrayerDay Value) : NidaEvent;

    public sealed record PreAdhan(PreAdhanSettings Value) : NidaEvent;

    public sealed record Audio(NidaAudioSettings Value) : NidaEvent;

    /// <summary>Nida's calculation: Aladhan method and Nida's own location (null: Nida follows Home Assistant's home).</summary>
    public sealed record Calculation(int Method, Coordinate? NidaHome) : NidaEvent;

    /// <summary>Home Assistant's home location from <c>get_config</c>.</summary>
    public sealed record HaHome(Coordinate? Value) : NidaEvent;

    public sealed record Endpoints(HaEndpoints Value) : NidaEvent;

    /// <summary>The address the live connection uses right now.</summary>
    public sealed record Route(ServerAddress Value) : NidaEvent;
}
