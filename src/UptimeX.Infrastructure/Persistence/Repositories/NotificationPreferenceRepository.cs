using Microsoft.EntityFrameworkCore;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Infrastructure.Persistence.Repositories;

public sealed class NotificationPreferenceRepository(AppDbContext dbContext) : INotificationPreferenceRepository
{
    public Task<NotificationPreference?> GetAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.NotificationPreferences.FirstOrDefaultAsync(
            preference => preference.TenantId == tenantId && preference.UserId == userId,
            cancellationToken);

    public void AddPreference(NotificationPreference preference) => dbContext.NotificationPreferences.Add(preference);

    public async Task<IReadOnlyList<Guid>> GetMutedEndpointIdsAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await dbContext.MutedEndpoints
            .AsNoTracking()
            .Where(muted => muted.TenantId == tenantId && muted.UserId == userId)
            .Select(muted => muted.EndpointId)
            .ToListAsync(cancellationToken);

    public Task<MutedEndpoint?> GetMutedAsync(Guid tenantId, Guid userId, Guid endpointId, CancellationToken cancellationToken = default) =>
        dbContext.MutedEndpoints.FirstOrDefaultAsync(
            muted => muted.TenantId == tenantId && muted.UserId == userId && muted.EndpointId == endpointId,
            cancellationToken);

    public void AddMuted(MutedEndpoint muted) => dbContext.MutedEndpoints.Add(muted);

    public void RemoveMuted(MutedEndpoint muted) => dbContext.MutedEndpoints.Remove(muted);
}
