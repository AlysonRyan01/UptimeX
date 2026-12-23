using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Endpoints.Commands.SetEndpointStatus;

public sealed class SetEndpointStatusHandler(
    SetEndpointStatusValidator validator,
    IEndpointRepository endpointRepository,
    IEndpointHealthRepository healthRepository,
    IIncidentRepository incidentRepository,
    IEndpointPauseRepository pauseRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    IDashboardNotifier dashboardNotifier,
    TimeProvider timeProvider,
    ILogger<SetEndpointStatusHandler>? logger = null)
{
    public async Task<Result<EndpointDto>> HandleAsync(
        SetEndpointStatusCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<EndpointDto>(validationError);
        }

        var endpoint = await endpointRepository.GetByIdAsync(
            currentUser.TenantId,
            command.Id,
            cancellationToken);

        if (endpoint is null)
        {
            return Result.Failure<EndpointDto>(Error.NotFound());
        }

        var wasActive = endpoint.IsActive;
        var now = timeProvider.GetUtcNow();
        var result = endpoint.SetActive(command.IsActive!.Value, now);
        if (result.IsFailure)
        {
            return Result.Failure<EndpointDto>(result.Error);
        }

        var health = await healthRepository.GetAsync(currentUser.TenantId, endpoint.Id, cancellationToken);
        Incident? closedIncident = null;

        if (wasActive && !endpoint.IsActive)
        {
            pauseRepository.Add(EndpointPause.Start(currentUser.TenantId, endpoint.Id, now));
        }
        else if (!wasActive && endpoint.IsActive)
        {
            health?.Reset(now);

            var pause = await pauseRepository.GetOpenAsync(currentUser.TenantId, endpoint.Id, cancellationToken);
            pause?.End(now);

            var incident = await incidentRepository.GetOpenByEndpointAsync(
                currentUser.TenantId,
                endpoint.Id,
                cancellationToken);
            if (incident is not null && incident.CloseByReactivation(now).IsSuccess)
            {
                closedIncident = incident;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        dashboardNotifier.Changed(currentUser.TenantId);

        if (closedIncident is not null)
        {
            logger?.LogInformation(
                "IncidentClosed incident {IncidentId} endpoint {EndpointId} status {Status}",
                closedIncident.Id,
                endpoint.Id,
                closedIncident.Status);
        }

        return Result.Success(EndpointDto.FromEntity(endpoint, health));
    }
}
