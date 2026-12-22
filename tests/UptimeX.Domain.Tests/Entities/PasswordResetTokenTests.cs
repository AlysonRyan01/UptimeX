using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Tests.Entities;

public sealed class PasswordResetTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    private static PasswordResetToken NewToken() =>
        PasswordResetToken.Issue(Guid.CreateVersion7(), "hash", Now, Lifetime);

    [Fact]
    public void Issue_CreatesPendingTokenExpiringInOneHour()
    {
        var userId = Guid.CreateVersion7();

        var token = PasswordResetToken.Issue(userId, "hash", Now, Lifetime);

        Assert.Equal(userId, token.UserId);
        Assert.Equal("hash", token.TokenHash);
        Assert.Equal(Now.AddHours(1), token.ExpiresAtUtc);
        Assert.True(token.IsPending(Now));
        Assert.True(token.IsPending(Now.AddMinutes(59)));
        Assert.False(token.IsPending(Now.AddHours(1)));
    }

    [Fact]
    public void Consume_Pending_MarksConsumedAndCannotBeUsedAgain()
    {
        var token = NewToken();

        var first = token.Consume(Now.AddMinutes(5));
        var second = token.Consume(Now.AddMinutes(6));

        Assert.True(first.IsSuccess);
        Assert.Equal(Now.AddMinutes(5), token.ConsumedAtUtc);
        Assert.True(second.IsFailure);
        Assert.Equal(ErrorType.Validation, second.Error.Type);
        Assert.Contains("token", second.Error.Errors.Keys);
        Assert.Equal(Now.AddMinutes(5), token.ConsumedAtUtc);
    }

    [Fact]
    public void Consume_Expired_FailsWithoutChanges()
    {
        var token = NewToken();

        var result = token.Consume(Now.AddHours(1).AddSeconds(1));

        Assert.True(result.IsFailure);
        Assert.Contains("token", result.Error.Errors.Keys);
        Assert.Null(token.ConsumedAtUtc);
    }

    [Fact]
    public void Consume_Invalidated_Fails()
    {
        var token = NewToken();
        token.Invalidate(Now.AddMinutes(1));

        var result = token.Consume(Now.AddMinutes(2));

        Assert.True(result.IsFailure);
        Assert.Null(token.ConsumedAtUtc);
    }

    [Fact]
    public void Invalidate_IsIdempotentAndIgnoresConsumedTokens()
    {
        var pending = NewToken();
        pending.Invalidate(Now.AddMinutes(1));
        pending.Invalidate(Now.AddMinutes(9));
        var consumed = NewToken();
        consumed.Consume(Now);
        consumed.Invalidate(Now.AddMinutes(1));

        Assert.Equal(Now.AddMinutes(1), pending.InvalidatedAtUtc);
        Assert.False(pending.IsPending(Now.AddMinutes(2)));
        Assert.Null(consumed.InvalidatedAtUtc);
    }

    [Fact]
    public void User_ChangePasswordHash_StoresHashAndClearsFailuresAndLockout()
    {
        var user = User.Register(Guid.CreateVersion7(), "Maria", "m@exemplo.com", "5511912345678", "old", Now).Value;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            user.RegisterFailedLogin(Now, 5, TimeSpan.FromMinutes(15));
        }

        user.ChangePasswordHash("new", Now.AddMinutes(1));

        Assert.Equal("new", user.PasswordHash);
        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LockoutEndUtc);
        Assert.False(user.IsLockedOut(Now.AddMinutes(1)));
    }
}
