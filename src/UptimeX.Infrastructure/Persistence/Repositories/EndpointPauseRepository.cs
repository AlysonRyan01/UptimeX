using Microsoft.EntityFrameworkCore;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Infrastructure.Persistence.Repositories;

public sealed class EndpointPauseRepository(AppDbContext dbContext) : IEndpointPauseRepository
{
    public void Add(EndpointPause pause) => dbContext.EndpointPauses.Add(pause);

    public Task<EndpointPause?> GetOpenAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default) =>
        dbContext.EndpointPauses.FirstOrDefaultAsync(
            pause => pause.TenantId == tenantId && pause.EndpointId == endpointId && pause.EndedAtUtc == null,
            cancellationToken);
}
