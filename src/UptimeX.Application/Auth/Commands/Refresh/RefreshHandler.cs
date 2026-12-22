using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Auth.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Auth.Commands.Refresh;

public sealed class RefreshHandler(
    ISessionRepository sessions,
    IUserRepository users,
    IAccessTokenIssuer accessTokenIssuer,
    IUnitOfWork unitOfWork,
    IOptions<AuthOptions> options,
    TimeProvider timeProvider,
    ILogger<RefreshHandler>? logger = null)
{
    public async Task<Result<AuthSession>> HandleAsync(
        RefreshCommand command,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return Result.Failure<AuthSession>(Session.InvalidRefreshToken);
        }

        var authOptions = options.Value;
        var now = timeProvider.GetUtcNow();
        var presented = await sessions.GetRefreshTokenByHashAsync(
            OpaqueToken.Hash(command.RefreshToken), cancellationToken);
        if (presented is null)
        {
            return Result.Failure<AuthSession>(Session.InvalidRefreshToken);
        }

        var session = await sessions.GetSessionAsync(presented.SessionId, cancellationToken);
        var user = session is null ? null : await users.GetByIdAsync(session.UserId, cancellationToken);
        if (session is null || user is null || !user.IsActive)
        {
            return Result.Failure<AuthSession>(Session.InvalidRefreshToken);
        }

        var wasRevoked = session.RevokedAtUtc is not null;
        var newToken = OpaqueToken.Generate();
        var rotation = session.Rotate(
            presented,
            OpaqueToken.Hash(newToken),
            now,
            TimeSpan.FromDays(authOptions.RefreshTokenDays),
            TimeSpan.FromSeconds(authOptions.RefreshReuseToleranceSeconds));

        try
        {
            // Persiste a rotação ou, em reuso suspeito, a revogação da sessão (uma única gravação).
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            // Outra requisição com o mesmo token venceu a corrida.
            return Result.Failure<AuthSession>(Session.InvalidRefreshToken);
        }

        if (rotation.IsFailure)
        {
            if (!wasRevoked && session.RevokedAtUtc is not null)
            {
                logger?.LogWarning(
                    "Reuso de refresh token detectado; sessão {SessionId} revogada (usuário {UserId}).",
                    session.Id,
                    user.Id);
            }
            else
            {
                logger?.LogInformation("Renovação de sessão negada (sessão {SessionId}).", session.Id);
            }

            return Result.Failure<AuthSession>(rotation.Error);
        }

        var organization = await users.GetOrganizationAsync(user.OrganizationId, cancellationToken);
        return organization is null
            ? Result.Failure<AuthSession>(Session.InvalidRefreshToken)
            : Result.Success(
                AuthResponses.Build(user, organization, session, newToken, accessTokenIssuer, now));
    }
}
