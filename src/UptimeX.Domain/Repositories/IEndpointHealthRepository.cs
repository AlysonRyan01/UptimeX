using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public sealed record ClaimedCheck(Guid EndpointId, Guid TenantId, Guid LeaseToken);

public interface IEndpointHealthRepository
{
    /// <summary>Linha de saúde (rastreada) de um endpoint do tenant, ou nula.</summary>
    Task<EndpointHealth?> GetAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, EndpointHealth>> GetByEndpointIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> endpointIds,
        CancellationToken cancellationToken = default);

    void Add(EndpointHealth health);

    /// <summary>Reivindica atomicamente endpoints vencidos (uma execução por endpoint, mesmo com várias instâncias).</summary>
    Task<IReadOnlyList<ClaimedCheck>> ClaimDueAsync(
        DateTimeOffset now,
        int limit,
        int leaseGraceSeconds,
        CancellationToken cancellationToken = default);

    /// <summary>Reivindica a trava de um endpoint para um pedido manual; falso se já houver execução vigente.</summary>
    Task<Guid?> TryClaimManualAsync(
        Guid tenantId,
        Guid endpointId,
        DateTimeOffset now,
        int leaseSeconds,
        CancellationToken cancellationToken = default);

    Task ReleaseLeaseAsync(Guid endpointId, Guid leaseToken, CancellationToken cancellationToken = default);

    /// <summary>Indica se o endpoint segue ativo e não excluído (leitura sem rastreamento).</summary>
    Task<bool> IsCheckableAsync(Guid endpointId, CancellationToken cancellationToken = default);
}
