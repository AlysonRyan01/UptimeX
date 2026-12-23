using FluentValidation;
using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Incidents.Dtos;
using UptimeX.Application.Notifications;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Incidents.Commands.ResolveIncident;

public sealed record ResolveIncidentCommand(Guid Id, string? Description);

public static class DescriptionRules
{
    public static void Apply<T>(AbstractValidator<T> validator, Func<T, string?> selector) =>
        validator.RuleFor(command => command).Custom((command, context) =>
        {
            var value = selector(command)?.Trim();
            if (string.IsNullOrEmpty(value))
            {
                context.AddFailure("description", "A descrição é obrigatória.");
            }
            else if (value.Length > Incident.MaxDescriptionLength)
            {
                context.AddFailure(
                    "description",
                    $"A descrição deve ter no máximo {Incident.MaxDescriptionLength} caracteres.");
            }
        });
}

public sealed class ResolveIncidentValidator : AbstractValidator<ResolveIncidentCommand>
{
    public ResolveIncidentValidator() => DescriptionRules.Apply(this, command => command.Description);
}

public sealed class ResolveIncidentHandler(
    ResolveIncidentValidator validator,
    IIncidentRepository incidentRepository,
    NotificationPlanner notificationPlanner,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    IDashboardNotifier dashboardNotifier,
    TimeProvider timeProvider,
    ILogger<ResolveIncidentHandler>? logger = null)
{
    public async Task<Result<IncidentDto>> HandleAsync(
        ResolveIncidentCommand command,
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

        var now = timeProvider.GetUtcNow();
        var resolved = incident.ResolveManually(command.Description, currentUser.UserId, now);
        if (resolved.IsFailure)
        {
            return Result.Failure<IncidentDto>(resolved.Error);
        }

        await notificationPlanner.OnIncidentResolvedAsync(incident, now, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure<IncidentDto>(Incident.AlreadyClosed);
        }

        dashboardNotifier.Changed(currentUser.TenantId);

        logger?.LogInformation(
            "IncidentClosed incident {IncidentId} endpoint {EndpointId} status {Status}",
            incident.Id,
            incident.EndpointId,
            incident.Status);

        var view = await incidentRepository.GetViewAsync(currentUser.TenantId, incident.Id, cancellationToken);
        return view is null
            ? Result.Failure<IncidentDto>(Error.NotFound())
            : Result.Success(IncidentDto.FromView(view, now));
    }
}
