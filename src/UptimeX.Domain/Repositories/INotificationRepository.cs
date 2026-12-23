using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public sealed record NotificationView(Notification Notification, string RecipientName);

public interface INotificationRepository
{
    void Add(Notification notification);

    Task<Notification?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetEligibleRecipientIdsAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetSentOpenRecipientIdsAsync(Guid tenantId, Guid incidentId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ClaimPublishableAsync(
        DateTimeOffset now,
        DateTimeOffset republishBefore,
        int limit,
        CancellationToken cancellationToken = default);

    Task ReleaseClaimAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationView>> ListByIncidentAsync(Guid tenantId, Guid incidentId, CancellationToken cancellationToken = default);
}
