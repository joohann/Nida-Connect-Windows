using System.Globalization;
using System.Text.RegularExpressions;
using NidaConnect.Core.Localization;

namespace NidaConnect.Core.Tests;

public partial class LocalizationTests
{
    private static readonly MemoryLanguageSource Source = new(new()
    {
        ["en"] = new() { ["a"] = "English A", ["b"] = "English B", ["n"] = "{0} in {1} min" },
        ["nl"] = new() { ["a"] = "Nederlands A", ["b"] = "", ["n"] = "{0} over {1} min" },
        ["zh-Hans"] = new() { ["a"] = "中文" },
        ["ar"] = new() { ["a"] = "عربي" },
    });

    [Fact]
    public void Uses_the_language_and_falls_back_to_english_for_missing_or_empty_keys()
    {
        var l = new FlatFileLocalizer(Source, CultureInfo.GetCultureInfo("nl-NL"));

        Assert.Equal("Nederlands A", l.T("a"));
        Assert.Equal("English B", l.T("b"));
        Assert.Equal("Asr over 25 min", l.T("n", "Asr", 25));
        Assert.Equal("missing.key", l.T("missing.key"));
    }

    [Theory]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("nl-BE", "nl")]
    [InlineData("pt-BR", "en")]
    public void Resolves_the_language_file_from_the_windows_language(string culture, string expected)
    {
        Assert.Equal(expected, LanguageResolver.Resolve(CultureInfo.GetCultureInfo(culture), Source.Languages, "en"));
    }

    [Fact]
    public void Arabic_is_right_to_left()
    {
        Assert.True(new FlatFileLocalizer(Source, CultureInfo.GetCultureInfo("ar-SA")).IsRightToLeft);
        Assert.False(new FlatFileLocalizer(Source, CultureInfo.GetCultureInfo("en-GB")).IsRightToLeft);
    }

    [Fact]
    public void Every_language_file_has_exactly_the_english_keys_and_placeholders()
    {
        var files = new JsonLanguageSource(Path.Combine(AppContext.BaseDirectory, "Strings"));
        var english = files.Load("en");
        Assert.NotEmpty(english);
        Assert.Equal(10, files.Languages.Count);

        foreach (var language in files.Languages.Where(l => l != "en"))
        {
            var table = files.Load(language);
            Assert.True(english.Keys.ToHashSet().SetEquals(table.Keys), $"{language} keys differ from en");
            foreach (var (key, text) in table.Where(p => p.Value.Length > 0))
            {
                Assert.True(Placeholders(english[key]).SetEquals(Placeholders(text)), $"{language}: {key} placeholders differ");
            }
        }
    }

    private static HashSet<string> Placeholders(string text) => [.. PlaceholderPattern().Matches(text).Select(m => m.Value)];

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex PlaceholderPattern();
}
