using FluentValidation;
using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Incidents.Commands.ResolveIncident;
using UptimeX.Application.Incidents.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Incidents.Commands.UpdateIncidentDescription;

public sealed record UpdateIncidentDescriptionCommand(Guid Id, string? Description);

public sealed class UpdateIncidentDescriptionValidator : AbstractValidator<UpdateIncidentDescriptionCommand>
{
    public UpdateIncidentDescriptionValidator() => DescriptionRules.Apply(this, command => command.Description);
}

public sealed class UpdateIncidentDescriptionHandler(
    UpdateIncidentDescriptionValidator validator,
    IIncidentRepository incidentRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<UpdateIncidentDescriptionHandler>? logger = null)
{
    public async Task<Result<IncidentDto>> HandleAsync(
        UpdateIncidentDescriptionCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<IncidentDto>(validationError);
        }

        var incident = await incidentRepository.GetByIdAsync(currentUser.TenantId, command.Id, cancellationToken);
        if (incident is null)
        {
            return Result.Failure<IncidentDto>(Error.NotFound());
        }

        var updated = incident.UpdateDescription(command.Description);
        if (updated.IsFailure)
        {
            return Result.Failure<IncidentDto>(updated.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger?.LogInformation(
            "IncidentDescriptionUpdated incident {IncidentId} endpoint {EndpointId}",
            incident.Id,
            incident.EndpointId);

        var view = await incidentRepository.GetViewAsync(currentUser.TenantId, incident.Id, cancellationToken);
        return view is null
            ? Result.Failure<IncidentDto>(Error.NotFound())
            : Result.Success(IncidentDto.FromView(view, timeProvider.GetUtcNow()));
    }
}
