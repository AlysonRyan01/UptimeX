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
    /// <summary>Média das verificações com resposta no período, só de endpoints não excluídos; nulo sem dados.</summary>
    Task<double?> GetAverageResponseTimeAsync(
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default);

    /// <summary>Verificações mais recentes da organização, só de endpoints não excluídos.</summary>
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

    /// <summary>Apaga até `batchSize` verificações anteriores a `cutoff`; devolve quantas foram apagadas.</summary>
    Task<int> PurgeOlderThanAsync(DateTimeOffset cutoff, int batchSize, CancellationToken cancellationToken = default);
}
