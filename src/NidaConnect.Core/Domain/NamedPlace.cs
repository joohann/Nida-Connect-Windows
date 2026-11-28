namespace NidaConnect.Core.Domain;

/// <summary>A place picked by name. Value object.</summary>
public sealed record NamedPlace(string Name, Coordinate Coordinate);
