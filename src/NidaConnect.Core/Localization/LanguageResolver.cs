using System.Globalization;

namespace NidaConnect.Core.Localization;

/// <summary>Picks the language file for a culture, walking up its parents (zh-CN, zh-Hans, zh), else the fallback.</summary>
public static class LanguageResolver
{
    public static string Resolve(CultureInfo culture, IReadOnlyCollection<string> available, string fallback)
    {
        for (var c = culture; !Equals(c, CultureInfo.InvariantCulture); c = c.Parent)
        {
            var match = available.FirstOrDefault(a => string.Equals(a, c.Name, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }
        return fallback;
    }
}
