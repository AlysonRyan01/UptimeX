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

public sealed record RecentCheckView(CheckResult Check, string EndpointName);

public interface ICheckResultRepository
{
    Task<double?> GetAverageResponseTimeAsync(
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecentCheckView>> ListRecentAsync(
        Guid tenantId,
        int take,
        CancellationToken cancellationToken = default);

    void Add(CheckResult result);

    Task<CheckHistoryPage> ListAsync(
        Guid tenantId,
        Guid endpointId,
        CheckHistoryFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<int> PurgeOlderThanAsync(DateTimeOffset cutoff, int batchSize, CancellationToken cancellationToken = default);
}
