using System.Diagnostics;
using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// API'nin hangi depolamayı kullandığını ve veritabanına şu an ulaşıp ulaşamadığını bildirir.
public class StatusService(IStudioRepository repository)
{
    // Bağlantı zaman aşımı 15 sn olsa da durum kontrolü en fazla 3 sn bekler; gösterge takılmaz.
    private static readonly TimeSpan PingTimeout = TimeSpan.FromSeconds(3);

    public async Task<StatusDto> GetStatusAsync(CancellationToken cancellationToken)
    {
        var persistent = repository.StorageName == "Postgres";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(PingTimeout);
        var started = Stopwatch.GetTimestamp();
        var reachable = await repository.PingAsync(timeout.Token);
        var latency = (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        var database = !persistent ? "none" : reachable ? "connected" : "unavailable";
        return new StatusDto(repository.StorageName.ToLowerInvariant(), persistent, database,
            persistent && reachable ? latency : null, DateTimeOffset.UtcNow);
    }
}
