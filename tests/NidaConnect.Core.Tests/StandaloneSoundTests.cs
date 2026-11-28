using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;
using NidaConnect.Core.Sounds;

namespace NidaConnect.Core.Tests;

public class StandaloneSoundTests
{
    private const string Sha = "7fd6ea8c1be5885244727af92f0122150c4fb54d1338eed455ca299897c03594";

    private static string Item(string id, string type, string url = "https://nida.majikan.nl/sounds/x.mp3", string sha = Sha) =>
        $$"""{ "id": "{{id}}", "label": "{{id}} label", "type": "{{type}}", "url": "{{url}}", "sha256": "{{sha}}" }""";

    private static string Manifest(params string[] items) => $$"""{ "version": 2, "items": [{{string.Join(',', items)}}] }""";

    [Fact]
    public void Reads_the_library_manifest()
    {
        var sounds = SoundCatalogParser.Parse(Manifest(Item("adhan_day_a", "day"), Item("jingle_nida_nl", "jingle")), "nida.majikan.nl");

        Assert.Equal(["adhan_day_a", "jingle_nida_nl"], sounds.Select(s => s.Id));
        Assert.Equal(CatalogSoundKind.Day, sounds[0].Kind);
        Assert.Equal("adhan_day_a label", sounds[0].Label);
    }

    [Fact]
    public void Skips_sounds_from_elsewhere_or_without_a_proper_checksum_or_id()
    {
        var sounds = SoundCatalogParser.Parse(Manifest(
            Item("adhan_day_a", "day", url: "http://nida.majikan.nl/sounds/x.mp3"),
            Item("adhan_day_b", "day", url: "https://elsewhere.example/x.mp3"),
            Item("adhan_day_c", "day", sha: "abc"),
            Item("../evil", "day"),
            Item("adhan_day_d", "unknown"),
            Item("adhan_day_e", "day")), "nida.majikan.nl");

        Assert.Equal(["adhan_day_e"], sounds.Select(s => s.Id));
    }

    [Fact]
    public void A_broken_manifest_gives_no_sounds()
    {
        Assert.Empty(SoundCatalogParser.Parse("not json", "nida.majikan.nl"));
        Assert.Empty(SoundCatalogParser.Parse("[]", "nida.majikan.nl"));
    }

    [Fact]
    public void The_language_jingle_follows_the_language_and_falls_back_to_english()
    {
        var settings = new StandaloneSettings();

        Assert.Equal("jingle_nida_nl", settings.SoundId(SoundCategory.PreAdhanJingle, "nl"));
        Assert.Equal("jingle_nida_en", settings.SoundId(SoundCategory.PreAdhanJingle, "ja"));
    }

    [Fact]
    public void The_choices_take_the_shape_of_nidas_sound_settings()
    {
        var audio = new StandaloneSettings().WithVolume(SoundCategory.Adhan, 150).Audio("de");

        Assert.Equal("catalog/adhan_day_ahmed_saeed_al_omrany.mp3", audio.File(SoundCategory.Adhan));
        Assert.Equal("catalog/adhan_fajr_ahmed_saeed_al_omrany.mp3", audio.File(SoundCategory.FajrAdhan));
        Assert.Equal("catalog/jingle_nida_de.mp3", audio.File(SoundCategory.PreAdhanJingle));
        Assert.Equal(100, audio.Volume(SoundCategory.Adhan));
        Assert.Equal(10, audio.Volume(SoundCategory.FajrAdhan));
    }

    [Fact]
    public async Task Choosing_a_voice_takes_its_fajr_adhan_too()
    {
        var preferences = new MemoryPreferences();
        var library = new StandaloneSoundLibrary(preferences,
            new Catalog(Sound("adhan_day_amer_marei", CatalogSoundKind.Day), Sound("adhan_fajr_amer_marei", CatalogSoundKind.Fajr),
                Sound("adhan_day_solo", CatalogSoundKind.Day)),
            new Downloads(), "en", NullLog.Instance);
        await library.LoadAsync();

        library.ChooseVoice(library.SoundsFor(SoundCategory.Adhan)[0]);
        Assert.Equal("adhan_fajr_amer_marei", preferences.Standalone.SoundId(SoundCategory.FajrAdhan));

        library.ChooseVoice(library.SoundsFor(SoundCategory.Adhan)[1]);
        Assert.Equal("adhan_day_solo", preferences.Standalone.SoundId(SoundCategory.Adhan));
        Assert.Equal("adhan_fajr_amer_marei", preferences.Standalone.SoundId(SoundCategory.FajrAdhan));
    }

    [Fact]
    public async Task Fetches_the_chosen_sounds_and_marks_the_ones_that_failed()
    {
        var downloads = new Downloads { Refuse = "jingle_nida_nl" };
        var library = new StandaloneSoundLibrary(new MemoryPreferences(),
            new Catalog(Sound("adhan_day_ahmed_saeed_al_omrany", CatalogSoundKind.Day), Sound("adhan_fajr_ahmed_saeed_al_omrany", CatalogSoundKind.Fajr),
                Sound("jingle_nida_nl", CatalogSoundKind.Jingle)),
            downloads, "nl", NullLog.Instance);

        await library.LoadAsync();

        Assert.Equal(["adhan_day_ahmed_saeed_al_omrany", "adhan_fajr_ahmed_saeed_al_omrany", "jingle_nida_nl"], downloads.Asked.Order());
        Assert.Equal([SoundCategory.PreAdhanJingle], library.Failed);
    }

    [Fact]
    public async Task An_unreachable_library_can_be_tried_again()
    {
        var catalog = new Catalog { Unreachable = true };
        var library = new StandaloneSoundLibrary(new MemoryPreferences(), catalog, new Downloads(), "en", NullLog.Instance);

        await library.LoadAsync();
        Assert.True(library.CatalogFailed);

        catalog.Unreachable = false;
        catalog.Sounds.Add(Sound("adhan_day_a", CatalogSoundKind.Day));
        await library.LoadAsync();
        Assert.False(library.CatalogFailed);
        Assert.Single(library.Catalog);
    }

    private static CatalogSound Sound(string id, CatalogSoundKind kind) =>
        new(id, id, kind, new Uri($"https://nida.majikan.nl/sounds/{id}.mp3"), Sha);

    private sealed class Catalog(params CatalogSound[] sounds) : ISoundCatalog
    {
        public List<CatalogSound> Sounds { get; } = [.. sounds];

        public bool Unreachable { get; set; }

        public Task<IReadOnlyList<CatalogSound>> LoadAsync(CancellationToken cancellationToken) => Unreachable
            ? throw new HttpRequestException("unreachable")
            : Task.FromResult<IReadOnlyList<CatalogSound>>([.. Sounds]);
    }

    private sealed class Downloads : ICatalogDownloads
    {
        public string? Refuse { get; init; }

        public List<string> Asked { get; } = [];

        public Task<bool> FetchAsync(CatalogSound sound, CancellationToken cancellationToken)
        {
            Asked.Add(sound.Id);
            return Task.FromResult(sound.Id != Refuse);
        }
    }
}
