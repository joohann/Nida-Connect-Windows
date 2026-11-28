namespace NidaConnect.Core.Domain;

/// <summary>A prayer whose time has just begun. Value object.</summary>
public sealed record StartedPrayer(Prayer Prayer, DateTimeOffset Time);
