using UptimeX.Application.Abstractions;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Notifications.Commands.SetEndpointMuted;

/// <summary>Silencia ou reativa os avisos de um endpoint para o usuário autenticado (idempotente).</summary>
public sealed class SetEndpointMutedHandler(
    IEndpointRepository endpointRepository,
    INotificationPreferenceRepository preferenceRepository,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result> HandleAsync(Guid endpointId, bool muted, CancellationToken cancellationToken = default)
    {
        var endpoint = await endpointRepository.GetByIdAsync(currentUser.TenantId, endpointId, cancellationToken);
        if (endpoint is null)
        {
            return Result.Failure(Error.NotFound());
        }

        var existing = await preferenceRepository.GetMutedAsync(
            currentUser.TenantId,
            currentUser.UserId,
            endpointId,
            cancellationToken);

        if (muted && existing is null)
        {
            preferenceRepository.AddMuted(
                MutedEndpoint.Create(currentUser.TenantId, currentUser.UserId, endpointId, timeProvider.GetUtcNow()));
        }
        else if (!muted && existing is not null)
        {
            preferenceRepository.RemoveMuted(existing);
        }
        else
        {
            return Result.Success();
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is UniqueConstraintViolationException or ConcurrencyConflictException)
        {
            // Outra requisição já aplicou a mesma mudança: o resultado desejado foi alcançado.
        }

        return Result.Success();
    }
}
