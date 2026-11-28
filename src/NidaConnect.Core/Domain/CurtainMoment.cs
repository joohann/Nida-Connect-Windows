namespace NidaConnect.Core.Domain;

/// <summary>A closed prayer curtain: for which prayer, and when it opens by itself. Value object.</summary>
public sealed record CurtainMoment(Prayer Prayer, DateTimeOffset Time, DateTimeOffset OpensAt);
