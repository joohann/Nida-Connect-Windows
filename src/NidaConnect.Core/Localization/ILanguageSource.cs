namespace NidaConnect.Core.Localization;

/// <summary>Reads the flat language files: one key-to-text table per language code.</summary>
public interface ILanguageSource
{
    /// <summary>The language codes there is a file for, such as "en", "nl" and "zh-Hans".</summary>
    IReadOnlyCollection<string> Languages { get; }

    /// <summary>The table for a language, or an empty table when there is none.</summary>
    IReadOnlyDictionary<string, string> Load(string language);
}
