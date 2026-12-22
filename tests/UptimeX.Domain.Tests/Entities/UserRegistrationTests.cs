using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;

namespace UptimeX.Domain.Tests.Entities;

public sealed class UserRegistrationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid OrganizationId = Guid.CreateVersion7();

    [Fact]
    public void Organization_Create_TrimsName()
    {
        var result = Organization.Create("  Acme Ltda  ", Now);

        Assert.True(result.IsSuccess);
        Assert.Equal("Acme Ltda", result.Value.Name);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
        Assert.Equal(Now, result.Value.CreatedAtUtc);
        Assert.Equal(Now, result.Value.UpdatedAtUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Organization_Create_RejectsEmptyName(string? name)
    {
        var result = Organization.Create(name, Now);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("organizationName", result.Error.Errors.Keys);
    }

    [Fact]
    public void Organization_Create_RejectsNameOver100Characters()
    {
        var result = Organization.Create(new string('a', 101), Now);

        Assert.True(result.IsFailure);
        Assert.Contains("organizationName", result.Error.Errors.Keys);
    }

    [Fact]
    public void Register_NormalizesNameEmailAndWhatsApp()
    {
        var result = User.Register(
            OrganizationId,
            "  Maria Silva ",
            "  Maria.Silva@Exemplo.COM ",
            "+55 (11) 91234-5678",
            "hash",
            Now);

        Assert.True(result.IsSuccess);
        var user = result.Value;
        Assert.Equal("Maria Silva", user.Name);
        Assert.Equal("Maria.Silva@Exemplo.COM", user.Email);
        Assert.Equal("MARIA.SILVA@EXEMPLO.COM", user.NormalizedEmail);
        Assert.Equal("5511912345678", user.WhatsAppNumber);
        Assert.Equal("hash", user.PasswordHash);
        Assert.Equal(OrganizationId, user.OrganizationId);
        Assert.True(user.IsActive);
        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LockoutEndUtc);
        Assert.Equal(Now, user.CreatedAtUtc);
    }

    [Fact]
    public void Register_EmailsDifferingOnlyByCaseHaveSameNormalizedEmail()
    {
        var first = User.Register(OrganizationId, "A", "joao@exemplo.com", "5511912345678", "h", Now).Value;
        var second = User.Register(OrganizationId, "B", "JOAO@Exemplo.com", "5511912345678", "h", Now).Value;

        Assert.Equal(first.NormalizedEmail, second.NormalizedEmail);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sem-arroba")]
    [InlineData("a@b")]
    [InlineData("com espaco@exemplo.com")]
    [InlineData("dois@@exemplo.com")]
    public void Register_RejectsInvalidEmail(string email)
    {
        var result = User.Register(OrganizationId, "Maria", email, "5511912345678", "hash", Now);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("email", result.Error.Errors.Keys);
    }

    [Fact]
    public void Register_RejectsEmailOver254Characters()
    {
        var email = new string('a', 250) + "@x.com";

        var result = User.Register(OrganizationId, "Maria", email, "5511912345678", "hash", Now);

        Assert.True(result.IsFailure);
        Assert.Contains("email", result.Error.Errors.Keys);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1234567")]
    [InlineData("1234567890123456")]
    [InlineData("abc12345678")]
    [InlineData("55 11 9999-AAAA")]
    public void Register_RejectsInvalidWhatsApp(string number)
    {
        var result = User.Register(OrganizationId, "Maria", "m@exemplo.com", number, "hash", Now);

        Assert.True(result.IsFailure);
        Assert.Contains("whatsAppNumber", result.Error.Errors.Keys);
    }

    [Theory]
    [InlineData("12345678")]
    [InlineData("123456789012345")]
    public void Register_AcceptsWhatsAppBoundaries(string number)
    {
        var result = User.Register(OrganizationId, "Maria", "m@exemplo.com", number, "hash", Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(number, result.Value.WhatsAppNumber);
    }

    [Fact]
    public void Register_RejectsEmptyOrTooLongName()
    {
        var empty = User.Register(OrganizationId, "  ", "m@exemplo.com", "5511912345678", "hash", Now);
        var tooLong = User.Register(OrganizationId, new string('a', 101), "m@exemplo.com", "5511912345678", "hash", Now);

        Assert.Contains("name", empty.Error.Errors.Keys);
        Assert.Contains("name", tooLong.Error.Errors.Keys);
    }

    [Fact]
    public void Register_ReportsAllInvalidFieldsTogether()
    {
        var result = User.Register(OrganizationId, "", "x", "1", "hash", Now);

        Assert.True(result.IsFailure);
        Assert.Contains("name", result.Error.Errors.Keys);
        Assert.Contains("email", result.Error.Errors.Keys);
        Assert.Contains("whatsAppNumber", result.Error.Errors.Keys);
    }

    [Fact]
    public void Session_Start_CreatesActiveSessionWithFirstRefreshToken()
    {
        var userId = Guid.CreateVersion7();

        var session = Session.Start(userId, "hash-1", Now, TimeSpan.FromDays(7));

        Assert.Equal(userId, session.UserId);
        Assert.Null(session.RevokedAtUtc);
        Assert.Equal(Now.AddDays(7), session.ExpiresAtUtc);
        Assert.Equal(Now, session.CreatedAtUtc);
        var token = Assert.Single(session.RefreshTokens);
        Assert.Equal("hash-1", token.TokenHash);
        Assert.Equal(session.Id, token.SessionId);
        Assert.Equal(Now.AddDays(7), token.ExpiresAtUtc);
        Assert.Null(token.UsedAtUtc);
    }
}
