namespace NidaConnect.App.Panel;

/// <summary>The panel's bottom line, as on the Mac: the state on the left, the route on the right.</summary>
/// <param name="Healthy">True shows a green check, false an orange warning.</param>
/// <param name="Route">"Nabu Casa", "External" or "Home"; null when there is none.</param>
/// <param name="RouteGlyph">A Segoe Fluent Icons glyph for the route.</param>
internal sealed record PanelFooter(string Status, bool Healthy, string? Route, string? RouteGlyph);
