using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Application.Auth.Dtos;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Auth.Commands.Register;

public sealed class RegisterHandler(
    RegisterValidator validator,
    IUserRepository users,
    ISessionRepository sessions,
    IPasswordHasher passwordHasher,
    IAccessTokenIssuer accessTokenIssuer,
    IUnitOfWork unitOfWork,
    IOptions<AuthOptions> options,
    TimeProvider timeProvider,
    ILogger<RegisterHandler>? logger = null)
{
    private static readonly Error EmailConflict = Error.Conflict(
        "email_already_registered",
        "Este e-mail já está cadastrado.");

    public async Task<Result<AuthSession>> HandleAsync(
        RegisterCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure<AuthSession>(validationError);
        }

        var now = timeProvider.GetUtcNow();
        var normalizedEmail = User.NormalizeEmail(command.Email);
        if (await users.EmailExistsAsync(normalizedEmail, cancellationToken))
        {
            logger?.LogInformation("Cadastro recusado: e-mail já cadastrado.");
            return Result.Failure<AuthSession>(EmailConflict);
        }

        var organizationName = string.IsNullOrWhiteSpace(command.OrganizationName)
            ? command.Name
            : command.OrganizationName;
        var organizationResult = Organization.Create(organizationName, now);
        if (organizationResult.IsFailure)
        {
            return Result.Failure<AuthSession>(organizationResult.Error);
        }

        var organization = organizationResult.Value;
        var userResult = User.Register(
            organization.Id,
            command.Name,
            command.Email,
            command.WhatsAppNumber,
            passwordHasher.Hash(command.Password!),
            now);
        if (userResult.IsFailure)
        {
            return Result.Failure<AuthSession>(userResult.Error);
        }

        var user = userResult.Value;
        var refreshToken = OpaqueToken.Generate();
        var session = Session.Start(
            user.Id,
            OpaqueToken.Hash(refreshToken),
            now,
            TimeSpan.FromDays(options.Value.RefreshTokenDays));

        users.Add(organization);
        users.Add(user);
        sessions.Add(session);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            logger?.LogInformation("Cadastro recusado: e-mail já cadastrado (corrida).");
            return Result.Failure<AuthSession>(EmailConflict);
        }

        logger?.LogInformation(
            "Cadastro concluído: usuário {UserId}, organização {OrganizationId}.",
            user.Id,
            organization.Id);

        return Result.Success(
            AuthResponses.Build(user, organization, session, refreshToken, accessTokenIssuer, now));
    }
}
