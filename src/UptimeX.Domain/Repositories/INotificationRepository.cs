using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public sealed record NotificationView(Notification Notification, string RecipientName);

public interface INotificationRepository
{
    void Add(Notification notification);

    /// <summary>Aviso rastreado; sem filtro de tenant porque o consumidor trabalha a partir da fila.</summary>
    Task<Notification?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Usuários da organização com avisos ligados e sem o endpoint silenciado.</summary>
    Task<IReadOnlyList<Guid>> GetEligibleRecipientIdsAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default);

    /// <summary>Usuários cujo aviso de abertura do incidente foi enviado.</summary>
    Task<IReadOnlyList<Guid>> GetSentOpenRecipientIdsAsync(Guid tenantId, Guid incidentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reserva (atomicamente, sem bloquear outras instâncias) avisos pendentes e vencidos, marcando-os como
    /// publicados, e devolve seus ids.
    /// </summary>
    Task<IReadOnlyList<Guid>> ClaimPublishableAsync(
        DateTimeOffset now,
        DateTimeOffset republishBefore,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>Desfaz a reserva de avisos que não puderam ser publicados.</summary>
    Task ReleaseClaimAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationView>> ListByIncidentAsync(Guid tenantId, Guid incidentId, CancellationToken cancellationToken = default);
}
