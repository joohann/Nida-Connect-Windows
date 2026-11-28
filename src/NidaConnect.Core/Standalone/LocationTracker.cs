using NidaConnect.Core.Diagnostics;
using NidaConnect.Core.Domain;

namespace NidaConnect.Core.Standalone;

/// <summary>
/// The PC's location, asked at most every <see cref="Every"/>, or after <see cref="RetryAfter"/> while Windows has
/// not given one; the last known one in between. Shared, so the services never ask Windows twice at once.
/// </summary>
public sealed class LocationTracker(ILocationProvider provider, ILog log)
{
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(1);

    private DateTimeOffset? _next;
    private Task<Coordinate?>? _asking;

    public Coordinate? Here { get; private set; }

    public LocationStatus Status { get; private set; } = LocationStatus.Unknown;

    public async Task<Coordinate?> CurrentAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (_next is { } next && now < next)
        {
            return Here;
        }
        if (_asking is { } running)
        {
            return await running.ConfigureAwait(true);
        }
        _asking = AskAsync(now, cancellationToken);
        try
        {
            return await _asking.ConfigureAwait(true);
        }
        finally
        {
            _asking = null;
        }
    }

    private async Task<Coordinate?> AskAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var fix = await provider.CurrentAsync(cancellationToken).ConfigureAwait(true);
        _next = now + (fix.Place is null ? RetryAfter : Every);
        if (fix.Status != Status || fix.Place is null)
        {
            log.Info($"location: {fix.Status}, {(fix.Place is null ? "no position" : "position known")}");
        }
        Status = fix.Status;
        if (fix.Place is { } place)
        {
            Here = place;
        }
        return Here;
    }
}
