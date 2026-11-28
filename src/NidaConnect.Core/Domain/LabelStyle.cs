namespace NidaConnect.Core.Domain;

/// <summary>How the label above the clock shows the next prayer.</summary>
public enum LabelStyle
{
    /// <summary>No label, only the tray icon.</summary>
    Icon,

    /// <summary>The clock time of the next prayer, such as 15:42.</summary>
    Time,

    /// <summary>The countdown only, such as 47:09.</summary>
    Compact,

    /// <summary>Prayer name and countdown, such as "Asr 47:09".</summary>
    Named,

    /// <summary>Prayer name and countdown, always with seconds.</summary>
    Precise,
}
