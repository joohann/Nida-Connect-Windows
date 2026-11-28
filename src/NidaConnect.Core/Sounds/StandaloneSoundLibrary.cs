using System.Collections.Immutable;
using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.State;

namespace NidaConnect.Core.Sounds;

/// <summary>
/// Without Home Assistant: the sounds this PC plays come from the Nida sound library on the web, like on the Mac.
/// Loads the library once, keeps the chosen sounds on the PC (checked against the library's SHA-256) and gives the
/// choices in the same shape as Nida's sound settings, so planning and playing work unchanged.
/// </summary>
public sealed class StandaloneSoundLibrary
{
    private readonly IPreferencesStore _preferences;
    private readonly ISoundCatalog _catalog;
    private readonly ICatalogDownloads _downloads;
    private readonly string _language;
    private readonly ILog _log;
    private Task? _loading;

    /// <param name="language">The app's two-letter language, for the voiced Nida jingle.</param>
    public StandaloneSoundLibrary(IPreferencesStore preferences, ISoundCatalog catalog, ICatalogDownloads downloads, string language, ILog log)
    {
        _preferences = preferences;
        _catalog = catalog;
        _downloads = downloads;
        _language = language;
        _log = log;
    }

    /// <summary>The library loaded, failed, or a download finished or failed.</summary>
    public event Action? Changed;

    public IReadOnlyList<CatalogSound> Catalog { get; private set; } = [];

    /// <summary>The library could not be reached on the last try.</summary>
    public bool CatalogFailed { get; private set; }

    /// <summary>Categories whose chosen sound could not be downloaded or did not match its checksum.</summary>
    public ImmutableHashSet<SoundCategory> Failed { get; private set; } = [];

    public NidaAudioSettings Audio => _preferences.Standalone.Audio(_language);

    public bool PlaySounds => _preferences.Standalone.PlaySounds;

    /// <summary>The library's sounds a category can take.</summary>
    public IReadOnlyList<CatalogSound> SoundsFor(SoundCategory category) =>
        [.. Catalog.Where(s => s.Kind == CatalogSound.KindFor(category))];

    /// <summary>The chosen id as stored, which can be <see cref="Domain.StandaloneSettings.LanguageJingle"/>.</summary>
    public string? Chosen(SoundCategory category) => _preferences.Standalone.SoundId(category);

    public int Volume(SoundCategory category) => _preferences.Standalone.Volume(category);

    /// <summary>The chosen sound's label, from the library or, before it loaded, its id.</summary>
    public string Label(SoundCategory category) => _preferences.Standalone.SoundId(category) is not { } id ? "-"
        : Catalog.FirstOrDefault(s => s.Id == id)?.Label ?? id;

    public void SetPlaySounds(bool on)
    {
        _preferences.Standalone = _preferences.Standalone with { PlaySounds = on };
        _ = LoadAsync();
    }

    public void Choose(SoundCategory category, string id)
    {
        _preferences.Standalone = _preferences.Standalone.WithSound(category, id);
        _ = LoadAsync();
    }

    /// <summary>Chooses the voice of the adhan; the Fajr adhan follows it when the library has that voice's Fajr version.</summary>
    public void ChooseVoice(CatalogSound day)
    {
        ArgumentNullException.ThrowIfNull(day);
        var settings = _preferences.Standalone.WithSound(SoundCategory.Adhan, day.Id);
        if (Catalog.Any(s => s.Id == day.FajrId && s.Kind == CatalogSoundKind.Fajr))
        {
            settings = settings.WithSound(SoundCategory.FajrAdhan, day.FajrId);
        }
        _preferences.Standalone = settings;
        _ = LoadAsync();
    }

    public void SetVolume(SoundCategory category, int volume) =>
        _preferences.Standalone = _preferences.Standalone.WithVolume(category, volume);

    /// <summary>
    /// Loads the library when it is not there yet (or failed before), then fetches the chosen sounds. Safe to call
    /// often: one load runs at a time and files already on the PC are not fetched again.
    /// </summary>
    public Task LoadAsync() => _loading is { IsCompleted: false } running ? running : _loading = LoadAndFetchAsync();

    private async Task LoadAndFetchAsync()
    {
        if (Catalog.Count == 0)
        {
            try
            {
                Catalog = await _catalog.LoadAsync(CancellationToken.None).ConfigureAwait(true);
                CatalogFailed = Catalog.Count == 0;
                _log.Info($"library: {Catalog.Count} sounds");
            }
#pragma warning disable CA1031 // The library is optional: any failure shows as "cannot be reached" with a retry.
            catch (Exception e)
#pragma warning restore CA1031
            {
                CatalogFailed = true;
                _log.Info($"library: not reachable ({e.GetType().Name})");
            }
            Changed?.Invoke();
        }
        if (Catalog.Count > 0 && PlaySounds)
        {
            await FetchChosenAsync().ConfigureAwait(true);
        }
    }

    private async Task FetchChosenAsync()
    {
        var failed = ImmutableHashSet<SoundCategory>.Empty;
        foreach (var category in SoundCategories.All)
        {
            var id = _preferences.Standalone.SoundId(category, _language);
            if (Catalog.FirstOrDefault(s => s.Id == id) is not { } sound
                || !await _downloads.FetchAsync(sound, CancellationToken.None).ConfigureAwait(true))
            {
                failed = failed.Add(category);
            }
        }
        if (!failed.SetEquals(Failed))
        {
            Failed = failed;
            Changed?.Invoke();
        }
    }
}
