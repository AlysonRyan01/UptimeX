using UptimeX.Domain.Common;

namespace UptimeX.Domain.Entities;

public sealed class Session
{
    public static readonly Error InvalidRefreshToken = Error.Unauthorized(
        "invalid_refresh_token",
        "Sessão inválida ou expirada. Entre novamente.");

    private readonly List<RefreshToken> _refreshTokens = [];

    private Session()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public DateTimeOffset? RevokedAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens;

    public static Session Start(Guid userId, string refreshTokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        var session = new Session
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            ExpiresAtUtc = now + lifetime,
            CreatedAtUtc = now
        };
        session._refreshTokens.Add(RefreshToken.Issue(session.Id, refreshTokenHash, now, lifetime));
        return session;
    }

    public Result Revoke(DateTimeOffset now)
    {
        RevokedAtUtc ??= now;
        return Result.Success();
    }

    public Result<RefreshToken> Rotate(
        RefreshToken presented,
        string newTokenHash,
        DateTimeOffset now,
        TimeSpan lifetime,
        TimeSpan reuseTolerance)
    {
        if (presented.SessionId != Id
            || RevokedAtUtc is not null
            || ExpiresAtUtc <= now
            || presented.ExpiresAtUtc <= now)
        {
            return Result.Failure<RefreshToken>(InvalidRefreshToken);
        }

        if (presented.UsedAtUtc is { } usedAt)
        {
            if (now - usedAt > reuseTolerance)
            {
                Revoke(now);
            }

            return Result.Failure<RefreshToken>(InvalidRefreshToken);
        }

        presented.MarkUsed(now);
        var next = RefreshToken.Issue(Id, newTokenHash, now, lifetime);
        _refreshTokens.Add(next);
        ExpiresAtUtc = now + lifetime;
        return Result.Success(next);
    }
}
