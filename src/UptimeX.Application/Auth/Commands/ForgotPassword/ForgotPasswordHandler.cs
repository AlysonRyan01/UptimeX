using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Common;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Auth.Commands.ForgotPassword;

/// <summary>
/// Resposta sempre igual (sucesso), exista ou não a conta e dê certo ou não a entrega,
/// para não revelar quais e-mails estão cadastrados.
/// </summary>
public sealed class ForgotPasswordHandler(
    ForgotPasswordValidator validator,
    IUserRepository users,
    IPasswordResetRepository resets,
    IPasswordResetNotifier notifier,
    IUnitOfWork unitOfWork,
    IOptions<AuthOptions> options,
    TimeProvider timeProvider,
    ILogger<ForgotPasswordHandler>? logger = null)
{
    public async Task<Result> HandleAsync(
        ForgotPasswordCommand command,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (validation.TryGetError(out var validationError))
        {
            return Result.Failure(validationError);
        }

        var authOptions = options.Value;
        var now = timeProvider.GetUtcNow();
        var user = await users.GetByNormalizedEmailAsync(User.NormalizeEmail(command.Email), cancellationToken);

        var token = OpaqueToken.Generate();
        var tokenHash = OpaqueToken.Hash(token);
        if (user is null || !user.IsActive)
        {
            return Result.Success();
        }

        foreach (var pending in await resets.GetPendingForUserAsync(user.Id, now, cancellationToken))
        {
            pending.Invalidate(now);
        }

        resets.Add(PasswordResetToken.Issue(
            user.Id,
            tokenHash,
            now,
            TimeSpan.FromMinutes(authOptions.ResetTokenMinutes)));

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is ConcurrencyConflictException or UniqueConstraintViolationException)
        {
            return Result.Success();
        }

        logger?.LogInformation("Recuperação de senha solicitada (usuário {UserId}).", user.Id);

        // O token vai no fragmento da URL (#token=): servidores e proxies nunca o recebem.
        var baseUrl = authOptions.FrontendBaseUrl.TrimEnd('/');
        notifier.Enqueue(user.WhatsAppNumber, $"{baseUrl}/redefinir-senha#token={token}");
        return Result.Success();
    }
}
