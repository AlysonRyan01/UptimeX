using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Tests.Entities;

public sealed class SessionRotationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);
    private static readonly TimeSpan Tolerance = TimeSpan.FromSeconds(10);

    private static (Session Session, RefreshToken Token) NewSession()
    {
        var session = Session.Start(Guid.CreateVersion7(), "hash-1", Now, Lifetime);
        return (session, session.RefreshTokens.Single());
    }

    [Fact]
    public void Rotate_ActiveToken_MarksUsedIssuesNewTokenAndExtendsSession()
    {
        var (session, token) = NewSession();
        var later = Now.AddDays(1);

        var result = session.Rotate(token, "hash-2", later, Lifetime, Tolerance);

        Assert.True(result.IsSuccess);
        Assert.Equal(later, token.UsedAtUtc);
        Assert.Equal("hash-2", result.Value.TokenHash);
        Assert.Equal(session.Id, result.Value.SessionId);
        Assert.Equal(later + Lifetime, result.Value.ExpiresAtUtc);
        Assert.Equal(later + Lifetime, session.ExpiresAtUtc);
        Assert.Equal(2, session.RefreshTokens.Count);
        Assert.Null(session.RevokedAtUtc);
    }

    [Fact]
    public void Rotate_TokenFromAnotherSession_IsUnauthorizedWithoutChanges()
    {
        var (session, _) = NewSession();
        var (_, foreignToken) = NewSession();

        var result = session.Rotate(foreignToken, "hash-2", Now, Lifetime, Tolerance);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        Assert.Equal("invalid_refresh_token", result.Error.Code);
        Assert.Null(foreignToken.UsedAtUtc);
        Assert.Single(session.RefreshTokens);
    }

    [Fact]
    public void Rotate_RevokedSession_IsUnauthorized()
    {
        var (session, token) = NewSession();
        session.Revoke(Now);

        var result = session.Rotate(token, "hash-2", Now.AddMinutes(1), Lifetime, Tolerance);

        Assert.Equal("invalid_refresh_token", result.Error.Code);
        Assert.Null(token.UsedAtUtc);
        Assert.Single(session.RefreshTokens);
    }

    [Fact]
    public void Rotate_ExpiredSession_IsUnauthorized()
    {
        var (session, token) = NewSession();

        var result = session.Rotate(token, "hash-2", Now + Lifetime, Lifetime, Tolerance);

        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        Assert.Null(token.UsedAtUtc);
    }

    [Fact]
    public void Rotate_ReuseWithinTolerance_IsUnauthorizedWithoutRevoking()
    {
        var (session, token) = NewSession();
        session.Rotate(token, "hash-2", Now.AddMinutes(1), Lifetime, Tolerance);

        var result = session.Rotate(token, "hash-3", Now.AddMinutes(1).AddSeconds(10), Lifetime, Tolerance);

        Assert.True(result.IsFailure);
        Assert.Equal("invalid_refresh_token", result.Error.Code);
        Assert.Null(session.RevokedAtUtc);
        Assert.Equal(2, session.RefreshTokens.Count);
    }

    [Fact]
    public void Rotate_ReuseAfterTolerance_RevokesTheWholeSession()
    {
        var (session, token) = NewSession();
        var rotatedAt = Now.AddMinutes(1);
        session.Rotate(token, "hash-2", rotatedAt, Lifetime, Tolerance);
        var reuseAt = rotatedAt.AddSeconds(11);

        var result = session.Rotate(token, "hash-3", reuseAt, Lifetime, Tolerance);

        Assert.True(result.IsFailure);
        Assert.Equal("invalid_refresh_token", result.Error.Code);
        Assert.Equal(reuseAt, session.RevokedAtUtc);
        Assert.Equal(2, session.RefreshTokens.Count);
    }

    [Fact]
    public void Revoke_IsIdempotentAndKeepsTheFirstTimestamp()
    {
        var (session, _) = NewSession();

        session.Revoke(Now.AddMinutes(1));
        session.Revoke(Now.AddMinutes(5));

        Assert.Equal(Now.AddMinutes(1), session.RevokedAtUtc);
    }
}
