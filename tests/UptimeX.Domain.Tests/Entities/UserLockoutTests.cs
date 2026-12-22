using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Tests.Entities;

public sealed class UserLockoutTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(15);

    private static User NewUser() =>
        User.Register(Guid.CreateVersion7(), "Maria", "m@exemplo.com", "5511912345678", "hash", Now).Value;

    [Fact]
    public void RegisterFailedLogin_BelowLimit_CountsWithoutLocking()
    {
        var user = NewUser();

        for (var attempt = 0; attempt < 4; attempt++)
        {
            user.RegisterFailedLogin(Now, 5, Lockout);
        }

        Assert.Equal(4, user.FailedLoginCount);
        Assert.Null(user.LockoutEndUtc);
        Assert.False(user.IsLockedOut(Now));
    }

    [Fact]
    public void RegisterFailedLogin_AtLimit_LocksForConfiguredPeriod()
    {
        var user = NewUser();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            user.RegisterFailedLogin(Now, 5, Lockout);
        }

        Assert.Equal(Now + Lockout, user.LockoutEndUtc);
        Assert.True(user.IsLockedOut(Now));
        Assert.True(user.IsLockedOut(Now.AddMinutes(14)));
        Assert.False(user.IsLockedOut(Now.AddMinutes(15)));
    }

    [Fact]
    public void RegisterFailedLogin_AfterLockoutExpired_StartsNewCycle()
    {
        var user = NewUser();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            user.RegisterFailedLogin(Now, 5, Lockout);
        }

        var later = Now.AddMinutes(20);
        user.RegisterFailedLogin(later, 5, Lockout);

        Assert.Equal(1, user.FailedLoginCount);
        Assert.False(user.IsLockedOut(later));
    }

    [Fact]
    public void RegisterSuccessfulLogin_ResetsCounterAndLockout()
    {
        var user = NewUser();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            user.RegisterFailedLogin(Now, 5, Lockout);
        }

        user.RegisterSuccessfulLogin(Now.AddMinutes(16));

        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LockoutEndUtc);
        Assert.False(user.IsLockedOut(Now.AddMinutes(16)));
    }
}
