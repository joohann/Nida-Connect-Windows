using System.Security.Cryptography;
using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Sounds;

namespace NidaConnect.Infrastructure.Sounds;

/// <summary>
/// Keeps sound files in a local folder: Nida's, downloaded once from Home Assistant's /local/nida/sounds/, the
/// folder Nida serves them from, and sounds from the Nida library, kept only when their SHA-256 matches. Only plain
/// relative paths are accepted, so a file never lands outside the folder.
/// </summary>
public sealed class FileSoundCache(string folder, HttpClient http, ILog log) : ISoundCache, ICatalogDownloads
{
    private const long MinBytes = 1000;
    private const long MaxBytes = 50_000_000;

    public string? LocalPath(string file)
    {
        if (!IsSafe(file))
        {
            return null;
        }
        var path = Path.Combine(folder, file.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(path) ? path : null;
    }

    public async Task FetchAsync(IReadOnlyCollection<string> files, ServerAddress server, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(server);
        foreach (var file in files.Distinct().Where(f => IsSafe(f) && LocalPath(f) is null))
        {
            try
            {
                using var response = await http.GetAsync(server.Resolve($"local/nida/sounds/{file}"), cancellationToken).ConfigureAwait(false);
                var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode || bytes.Length < MinBytes || bytes.Length > MaxBytes)
                {
                    log.Info($"sound: {file} not downloaded ({(int)response.StatusCode}, {bytes.Length} bytes)");
                    continue;
                }
                await SaveAsync(file, bytes, cancellationToken).ConfigureAwait(false);
                log.Info($"sound: downloaded {file}");
            }
            catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException)
            {
                log.Info($"sound: {file} download failed ({e.GetType().Name})");
            }
        }
    }

    public async Task<bool> FetchAsync(CatalogSound sound, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sound);
        var file = CatalogSound.File(sound.Id);
        if (!CatalogSound.IsSafeId(sound.Id) || !IsSafe(file))
        {
            return false;
        }
        if (LocalPath(file) is not null)
        {
            return true;
        }
        try
        {
            using var response = await http.GetAsync(sound.Url, cancellationToken).ConfigureAwait(false);
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || bytes.Length < MinBytes || bytes.Length > MaxBytes)
            {
                log.Info($"library: {sound.Id} not downloaded ({(int)response.StatusCode}, {bytes.Length} bytes)");
                return false;
            }
            if (!string.Equals(Convert.ToHexStringLower(SHA256.HashData(bytes)), sound.Sha256, StringComparison.Ordinal))
            {
                log.Info($"library: {sound.Id} does not match its checksum");
                return false;
            }
            await SaveAsync(file, bytes, cancellationToken).ConfigureAwait(false);
            log.Info($"library: downloaded {sound.Id}");
            return true;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException)
        {
            log.Info($"library: {sound.Id} download failed ({e.GetType().Name})");
            return false;
        }
    }

    private async Task SaveAsync(string file, byte[] bytes, CancellationToken cancellationToken)
    {
        var target = Path.Combine(folder, file.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temporary = target + ".tmp";
        await File.WriteAllBytesAsync(temporary, bytes, cancellationToken).ConfigureAwait(false);
        File.Move(temporary, target, overwrite: true);
    }

    /// <summary>A relative path from Nida: no "." or ".." parts, no absolute path, only plain characters.</summary>
    public static bool IsSafe(string file) =>
        NidaOptions.IsSafeFile(file)
        && file.Length > 0
        && file.Split('/').All(part => part.Length > 0 && part != "." && part != "..");
}
