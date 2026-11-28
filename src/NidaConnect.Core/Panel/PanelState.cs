namespace NidaConnect.Core.Panel;

/// <summary>One prayer in today's list. Value object.</summary>
public sealed record PanelRow(string Name, string Time, bool IsNext, bool IsPast);

/// <summary>What the panel shows at one moment. Value object.</summary>
/// <param name="Title">"Asr at 15:16", or the waiting text when there are no times.</param>
/// <param name="Countdown">"00:47:09"; empty without times.</param>
/// <param name="Progress">0 to 1 from the previous prayer to the next; null when unknown.</param>
/// <param name="Note">Shown under the countdown, such as the estimate after Isha; null for none.</param>
/// <param name="Hijri">The hijri date with a holiday, if any; null when unknown.</param>
public sealed record PanelState(
    string Title,
    string Countdown,
    double? Progress,
    string? Note,
    IReadOnlyList<PanelRow> Rows,
    string? Hijri);
