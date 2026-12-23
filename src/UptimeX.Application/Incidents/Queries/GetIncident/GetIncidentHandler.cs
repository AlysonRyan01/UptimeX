using UptimeX.Application.Abstractions;
using UptimeX.Application.Incidents.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Incidents.Queries.GetIncident;

public sealed class GetIncidentHandler(
    IIncidentRepository incidentRepository,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public async Task<Result<IncidentDto>> HandleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var view = await incidentRepository.GetViewAsync(currentUser.TenantId, id, cancellationToken);

        return view is null
            ? Result.Failure<IncidentDto>(Error.NotFound())
            : Result.Success(IncidentDto.FromView(view, timeProvider.GetUtcNow()));
    }
}
