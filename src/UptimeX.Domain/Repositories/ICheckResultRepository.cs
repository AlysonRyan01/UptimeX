using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public sealed record CheckHistoryFilter(
    DateTimeOffset? From,
    DateTimeOffset? To,
    bool? IsSuccess,
    int? StatusCode);

public sealed record CheckHistoryPage(
    IReadOnlyList<CheckResult> Items,
    int Total,
    int Successes,
    double? AverageResponseTimeMs);

public interface ICheckResultRepository
{
    void Add(CheckResult result);

    Task<CheckHistoryPage> ListAsync(
        Guid tenantId,
        Guid endpointId,
        CheckHistoryFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>Apaga até `batchSize` verificações anteriores a `cutoff`; devolve quantas foram apagadas.</summary>
    Task<int> PurgeOlderThanAsync(DateTimeOffset cutoff, int batchSize, CancellationToken cancellationToken = default);
}
