using FluentValidation;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Notifications.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Notifications.Commands.UpdatePreferences;

public sealed record UpdatePreferencesCommand(bool? IncidentAlertsEnabled);

public sealed class UpdatePreferencesValidator : AbstractValidator<UpdatePreferencesCommand>
{
    public UpdatePreferencesValidator() =>
        RuleFor(command => command.IncidentAlertsEnabled)
            .NotNull()
            .WithName("incidentAlertsEnabled")
            .WithMessage("Informe se os avisos de incidentes estão ligados.");
}

public sealed class UpdatePreferencesHandler(
    UpdatePreferencesValidator validator,
    INotificationPreferenceRepository preferenceRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<NotificationPreferencesDto>> HandleAsync(
        UpdatePreferencesCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<NotificationPreferencesDto>(validationError);
        }

        var enabled = command.IncidentAlertsEnabled!.Value;
        var now = timeProvider.GetUtcNow();
        var preference = await preferenceRepository.GetAsync(currentUser.TenantId, currentUser.UserId, cancellationToken);
        if (preference is null)
        {
            preferenceRepository.AddPreference(
                NotificationPreference.Create(currentUser.TenantId, currentUser.UserId, enabled, now));
        }
        else
        {
            preference.SetIncidentAlerts(enabled, now);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            // Duas gravações simultâneas da primeira preferência: a outra venceu; reaplica sobre a existente.
            return Result.Failure<NotificationPreferencesDto>(
                Error.Conflict("preferences_conflict", "As preferências foram alteradas ao mesmo tempo. Tente novamente."));
        }

        var muted = await preferenceRepository.GetMutedEndpointIdsAsync(currentUser.TenantId, currentUser.UserId, cancellationToken);
        return Result.Success(new NotificationPreferencesDto(enabled, muted));
    }
}
