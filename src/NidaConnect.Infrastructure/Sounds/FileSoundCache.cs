using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.HomeAssistant;
using NidaConnect.Core.Sounds;

namespace NidaConnect.Infrastructure.Sounds;

/// <summary>
/// Keeps Nida's sound files in a local folder, downloaded once from Home Assistant's /local/nida/sounds/, the
/// folder Nida serves them from. Only plain relative paths are accepted, so a file never lands outside the folder.
/// </summary>
public sealed class FileSoundCache(string folder, HttpClient http, ILog log) : ISoundCache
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
                var target = Path.Combine(folder, file.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                var temporary = target + ".tmp";
                await File.WriteAllBytesAsync(temporary, bytes, cancellationToken).ConfigureAwait(false);
                File.Move(temporary, target, overwrite: true);
                log.Info($"sound: downloaded {file}");
            }
            catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException)
            {
                log.Info($"sound: {file} download failed ({e.GetType().Name})");
            }
        }
    }

    /// <summary>A relative path from Nida: no "." or ".." parts, no absolute path, only plain characters.</summary>
    public static bool IsSafe(string file) =>
        NidaOptions.IsSafeFile(file)
        && file.Length > 0
        && file.Split('/').All(part => part.Length > 0 && part != "." && part != "..");
}
