using Microsoft.Extensions.Logging;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Common;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Auth.Commands.Logout;

/// <summary>Encerra apenas a sessão do refresh token apresentado; é idempotente.</summary>
public sealed class LogoutHandler(
    ISessionRepository sessions,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<LogoutHandler>? logger = null)
{
    public async Task<Result> HandleAsync(
        LogoutCommand command,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return Result.Success();
        }

        var token = await sessions.GetRefreshTokenByHashAsync(
            OpaqueToken.Hash(command.RefreshToken), cancellationToken);
        var session = token is null ? null : await sessions.GetSessionAsync(token.SessionId, cancellationToken);
        if (session is null || session.RevokedAtUtc is not null)
        {
            return Result.Success();
        }

        session.Revoke(timeProvider.GetUtcNow());
        logger?.LogInformation("Logout: sessão {SessionId} encerrada (usuário {UserId}).", session.Id, session.UserId);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            // Outra requisição alterou a sessão; o objetivo (sessão encerrada) vale do mesmo jeito.
        }

        return Result.Success();
    }
}
