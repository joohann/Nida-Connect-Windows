using System.Globalization;

namespace NidaConnect.Core.Localization;

/// <summary>
/// Looks up keys in the chosen language and falls back to English (the source) when a key is missing or empty.
/// A key missing everywhere is shown as the key itself, so it stands out.
/// </summary>
public sealed class FlatFileLocalizer : ILocalizer
{
    public const string SourceLanguage = "en";

    private readonly IReadOnlyDictionary<string, string> _texts;
    private readonly IReadOnlyDictionary<string, string> _fallback;

    /// <param name="language">A language code to force, or null to follow <paramref name="uiCulture"/>.</param>
    public FlatFileLocalizer(ILanguageSource source, CultureInfo uiCulture, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var shown = language ?? LanguageResolver.Resolve(uiCulture, source.Languages, SourceLanguage);
        _texts = source.Load(shown);
        _fallback = shown == SourceLanguage ? _texts : source.Load(SourceLanguage);
        Culture = CultureInfo.GetCultureInfo(shown);
        IsRightToLeft = Culture.TextInfo.IsRightToLeft;
    }

    public CultureInfo Culture { get; }

    public bool IsRightToLeft { get; }

    public string T(string key, params object[] args)
    {
        var format = Lookup(key);
        if (args.Length == 0)
        {
            return format;
        }
        try
        {
            return string.Format(Culture, format, args);
        }
        catch (FormatException)
        {
            return format;
        }
    }

    private string Lookup(string key)
    {
        if (_texts.TryGetValue(key, out var text) && !string.IsNullOrEmpty(text))
        {
            return text;
        }
        if (_fallback.TryGetValue(key, out var source) && !string.IsNullOrEmpty(source))
        {
            return source;
        }
        return key;
    }
}
