using System.Globalization;
using NidaConnect.Core.Diagnostics;

namespace NidaConnect.Infrastructure.Diagnostics;

/// <summary>Appends timestamped lines to one text file, starting over when it grows past <see cref="MaxBytes"/>.</summary>
public sealed class FileLog(string path) : ILog
{
    public const long MaxBytes = 256 * 1024;

    private readonly Lock _gate = new();

    public void Info(string message)
    {
        var line = string.Create(CultureInfo.InvariantCulture, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz} {message}{Environment.NewLine}");
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                {
                    File.Delete(path);
                }
                File.AppendAllText(path, line);
            }
            catch (IOException)
            {
                // Logging must never break the app.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
