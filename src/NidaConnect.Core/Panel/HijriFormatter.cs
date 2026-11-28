using NidaConnect.Core.Domain;
using NidaConnect.Core.Localization;

namespace NidaConnect.Core.Panel;

/// <summary>Writes a hijri date with the month name from the language files, such as "12 Jumada al-Akhirah 1448".</summary>
public sealed class HijriFormatter(ILocalizer l)
{
    public string Format(HijriDate date)
    {
        ArgumentNullException.ThrowIfNull(date);
        var month = date.Month is >= 1 and <= 12 ? l.T($"hijri.month.{date.Month}") : date.Month.ToString(l.Culture);
        var text = l.T("hijri.date", date.Day, month, date.Year);
        return string.IsNullOrWhiteSpace(date.Holiday) ? text : $"{text} · {date.Holiday}";
    }
}
