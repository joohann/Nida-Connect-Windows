using NidaConnect.Core.HomeAssistant;

namespace NidaConnect.Core.Sounds;

/// <summary>Plays one sound at a time.</summary>
public interface ISoundPlayer
{
    /// <summary>The sound played to its end.</summary>
    event Action? Finished;

    /// <summary>Starts the file at 0 to 100 percent volume; false when it cannot be played.</summary>
    bool Play(string path, int volume);

    void StopPlaying();
}

/// <summary>Pauses whatever media plays while the PC plays the pre-adhan or the adhan, and resumes it after.</summary>
public interface IMediaControl
{
    /// <summary>Pauses the media that is playing. True when it paused something.</summary>
    Task<bool> PauseIfPlayingAsync();

    /// <summary>Resumes only what was paused, so nothing starts that was not playing.</summary>
    Task ResumeAsync();
}

/// <summary>Local copies of Nida's sound files, so they also play without a connection.</summary>
public interface ISoundCache
{
    /// <summary>The local file for a Nida sound path, or null when it is not there (yet).</summary>
    string? LocalPath(string file);

    /// <summary>Downloads the files that are not there yet, from Home Assistant's /local/nida/sounds/.</summary>
    Task FetchAsync(IReadOnlyCollection<string> files, ServerAddress server, CancellationToken cancellationToken);
}

/// <summary>The Nida sound library on the web.</summary>
public interface ISoundCatalog
{
    /// <summary>All sounds in the library; throws when it cannot be reached.</summary>
    Task<IReadOnlyList<CatalogSound>> LoadAsync(CancellationToken cancellationToken);
}

/// <summary>Local copies of sounds from the Nida library.</summary>
public interface ICatalogDownloads
{
    /// <summary>Downloads a library sound once and keeps it only when its SHA-256 matches. True when it is there.</summary>
    Task<bool> FetchAsync(CatalogSound sound, CancellationToken cancellationToken);
}
