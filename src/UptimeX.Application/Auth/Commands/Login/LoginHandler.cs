using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Auth.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Auth.Commands.Login;

public sealed class LoginHandler(
    IUserRepository users,
    ISessionRepository sessions,
    IPasswordHasher passwordHasher,
    IAccessTokenIssuer accessTokenIssuer,
    IUnitOfWork unitOfWork,
    IOptions<AuthOptions> options,
    TimeProvider timeProvider,
    ILogger<LoginHandler>? logger = null)
{
    public async Task<Result<AuthSession>> HandleAsync(
        LoginCommand command,
        CancellationToken cancellationToken = default)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(command.Email))
        {
            errors["email"] = ["Informe o e-mail."];
        }

        if (string.IsNullOrEmpty(command.Password))
        {
            errors["password"] = ["Informe a senha."];
        }

        if (errors.Count > 0)
        {
            return Result.Failure<AuthSession>(Error.Validation("Dados inválidos.", errors));
        }

        var authOptions = options.Value;
        var now = timeProvider.GetUtcNow();
        var user = await users.GetByNormalizedEmailAsync(User.NormalizeEmail(command.Email), cancellationToken);

        // Conta inexistente, inativa ou bloqueada gasta o mesmo tempo de hash de uma senha errada,
        // para que o tempo de resposta não revele a situação da conta.
        if (user is null || !user.IsActive || user.IsLockedOut(now))
        {
            passwordHasher.Hash(command.Password!);
            logger?.LogWarning(
                "Falha de login: conta inexistente, inativa ou bloqueada (usuário {UserId}, bloqueada: {LockedOut}).",
                user?.Id,
                user?.IsLockedOut(now));
            return Result.Failure<AuthSession>(AuthResponses.InvalidCredentials);
        }

        var verification = passwordHasher.Verify(user.PasswordHash, command.Password!);
        if (verification == PasswordVerification.Failed)
        {
            user.RegisterFailedLogin(
                now,
                authOptions.MaxFailedLoginAttempts,
                TimeSpan.FromMinutes(authOptions.LockoutMinutes));
            logger?.LogWarning("Falha de login: senha incorreta (usuário {UserId}).", user.Id);
            if (user.IsLockedOut(now))
            {
                logger?.LogWarning("Conta bloqueada temporariamente após falhas de login (usuário {UserId}).", user.Id);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<AuthSession>(AuthResponses.InvalidCredentials);
        }

        user.RegisterSuccessfulLogin(now);
        if (verification == PasswordVerification.SuccessRehashNeeded)
        {
            user.ChangePasswordHash(passwordHasher.Hash(command.Password!), now);
        }

        var organization = await users.GetOrganizationAsync(user.OrganizationId, cancellationToken);
        if (organization is null)
        {
            return Result.Failure<AuthSession>(AuthResponses.InvalidCredentials);
        }

        var refreshToken = OpaqueToken.Generate();
        var session = Session.Start(
            user.Id,
            OpaqueToken.Hash(refreshToken),
            now,
            TimeSpan.FromDays(authOptions.RefreshTokenDays));
        sessions.Add(session);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger?.LogInformation("Login realizado: usuário {UserId}, sessão {SessionId}.", user.Id, session.Id);

        return Result.Success(
            AuthResponses.Build(user, organization, session, refreshToken, accessTokenIssuer, now));
    }
}
