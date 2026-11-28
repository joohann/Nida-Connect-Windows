namespace NidaConnect.Core.Domain;

/// <summary>Hijri date fields from Nida's sensors. <see cref="Holiday"/> is null when there is none.</summary>
public sealed record HijriDate(int Day, int Month, int Year, string? Holiday);
