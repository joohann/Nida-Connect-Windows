using NidaConnect.Core.Domain;

namespace NidaConnect.Core.Sounds;

public enum SoundKind
{
    PreAdhan,
    Adhan,
}

/// <summary>Something to play now. Value object.</summary>
public sealed record PlannedSound(Prayer Prayer, SoundKind Kind, string File, int Volume);
