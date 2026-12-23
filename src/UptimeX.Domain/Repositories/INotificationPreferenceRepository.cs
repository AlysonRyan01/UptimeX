using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Repositories;

public interface INotificationPreferenceRepository
{
    /// <summary>Preferência rastreada do usuário, ou nula (padrão: avisos ligados).</summary>
    Task<NotificationPreference?> GetAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default);

    void AddPreference(NotificationPreference preference);

    Task<IReadOnlyList<Guid>> GetMutedEndpointIdsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default);

    Task<MutedEndpoint?> GetMutedAsync(Guid tenantId, Guid userId, Guid endpointId, CancellationToken cancellationToken = default);

    void AddMuted(MutedEndpoint muted);

    void RemoveMuted(MutedEndpoint muted);
}
