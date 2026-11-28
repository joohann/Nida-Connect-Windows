using System.Globalization;

namespace NidaConnect.Core.Localization;

/// <summary>Looks up visible text by key. All text the user sees goes through this.</summary>
public interface ILocalizer
{
    /// <summary>The text for <paramref name="key"/>, formatted with <paramref name="args"/> ({0}, {1}, ...).</summary>
    string T(string key, params object[] args);

    /// <summary>The language the texts are shown in.</summary>
    CultureInfo Culture { get; }

    /// <summary>True for languages written right to left, such as Arabic.</summary>
    bool IsRightToLeft { get; }
}
