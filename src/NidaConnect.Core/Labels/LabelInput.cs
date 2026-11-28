using NidaConnect.Core.Domain;

namespace NidaConnect.Core.Labels;

/// <summary>Everything the label depends on at one moment. Value object.</summary>
/// <param name="Signal">The prayer the gold label is shown for, from <see cref="PrayerSignalTracker"/>.</param>
public sealed record LabelInput(PrayerDay Day, PreAdhanSettings PreAdhan, AppSettings Settings, DateTimeOffset Now, Prayer? Signal);
