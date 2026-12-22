using UptimeX.Domain.Common;

namespace UptimeX.Domain.Entities;

public sealed class PasswordResetToken
{
    public const string InvalidTokenMessage = "O link de redefinição é inválido ou expirou. Solicite um novo.";

    private PasswordResetToken()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public DateTimeOffset? ConsumedAtUtc { get; private set; }

    public DateTimeOffset? InvalidatedAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static PasswordResetToken Issue(Guid userId, string tokenHash, DateTimeOffset now, TimeSpan lifetime) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TokenHash = tokenHash,
            ExpiresAtUtc = now + lifetime,
            CreatedAtUtc = now
        };

    /// <summary>Pendente = não consumido, não substituído e não expirado.</summary>
    public bool IsPending(DateTimeOffset now) =>
        ConsumedAtUtc is null && InvalidatedAtUtc is null && ExpiresAtUtc > now;

    /// <summary>Uso único: só um token pendente pode ser consumido; os demais estados falham sem alterar nada.</summary>
    public Result Consume(DateTimeOffset now)
    {
        if (!IsPending(now))
        {
            return Result.Failure(Error.Validation("token", InvalidTokenMessage));
        }

        ConsumedAtUtc = now;
        return Result.Success();
    }

    /// <summary>Marca como substituído por uma nova solicitação. Idempotente e ignora tokens já consumidos.</summary>
    public void Invalidate(DateTimeOffset now)
    {
        if (ConsumedAtUtc is null)
        {
            InvalidatedAtUtc ??= now;
        }
    }
}
