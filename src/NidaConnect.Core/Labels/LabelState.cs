namespace NidaConnect.Core.Labels;

/// <summary>What the label above the clock and the tray icon show at one moment. Value object.</summary>
/// <param name="ShowLabel">False in the icon style: only the tray icon shows.</param>
/// <param name="Text">The label text, such as "Asr 47:09"; also the tray tooltip.</param>
/// <param name="HideColons">Draw the colons transparent for the blink, so the width stays the same.</param>
/// <param name="Dimmed">Draw the gold label lighter, for its pulse.</param>
public sealed record LabelState(bool ShowLabel, string Text, LabelTone Tone, bool ShowMoon, bool HideColons, bool Dimmed);
