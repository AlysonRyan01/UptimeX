using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Auth.Commands.ResetPassword;

public sealed class ResetPasswordHandler(
    ResetPasswordValidator validator,
    IUserRepository users,
    IPasswordResetRepository resets,
    ISessionRepository sessions,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<ResetPasswordHandler>? logger = null)
{
    private static readonly Error InvalidToken = Error.Validation("token", PasswordResetToken.InvalidTokenMessage);

    public async Task<Result> HandleAsync(
        ResetPasswordCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure(validationError);
        }

        var now = timeProvider.GetUtcNow();
        var reset = await resets.GetByHashAsync(OpaqueToken.Hash(command.Token!), cancellationToken);
        var user = reset is null ? null : await users.GetByIdAsync(reset.UserId, cancellationToken);
        if (reset is null || user is null || !user.IsActive)
        {
            return Result.Failure(InvalidToken);
        }

        var consumed = reset.Consume(now);
        if (consumed.IsFailure)
        {
            return consumed;
        }

        user.ChangePasswordHash(passwordHasher.Hash(command.NewPassword!), now);
        foreach (var other in await resets.GetPendingForUserAsync(user.Id, now, cancellationToken))
        {
            other.Invalidate(now);
        }

        // Todas as sessões do usuário caem juntas com a troca de senha (mesma unidade de trabalho).
        await sessions.RevokeAllForUserAsync(user.Id, now, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            // Outra requisição consumiu o mesmo token primeiro.
            return Result.Failure(InvalidToken);
        }

        logger?.LogInformation("Senha redefinida; sessões revogadas (usuário {UserId}).", user.Id);
        return Result.Success();
    }
}
