using UptimeX.Application.Auth;
using UptimeX.Application.Auth.Commands.ForgotPassword;
using UptimeX.Application.Auth.Commands.ResetPassword;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;

namespace UptimeX.Application.Tests.Auth;

public sealed class ForgotAndResetPasswordTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private readonly InMemoryUserRepository _users = new();
    private readonly InMemorySessionRepository _sessions = new();
    private readonly InMemoryPasswordResetRepository _resets = new();
    private readonly CapturingNotifier _notifier = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FixedTimeProvider _time = new(Start);
    private readonly User _user;

    public ForgotAndResetPasswordTests()
    {
        var organization = Organization.Create("Acme", Start).Value;
        _user = User.Register(organization.Id, "Maria", "m@exemplo.com", "5511912345678", "hash:antiga-senha-123", Start).Value;
        _users.Add(organization);
        _users.Add(_user);
    }

    private ForgotPasswordHandler CreateForgot() =>
        new(new ForgotPasswordValidator(), _users, _resets, _notifier, _unitOfWork, TestAuthOptions.Default(), _time);

    private ResetPasswordHandler CreateReset() =>
        new(new ResetPasswordValidator(), _users, _resets, _sessions, _hasher, _unitOfWork, _time);

    private static string TokenFrom(string link) => link[(link.IndexOf("#token=", StringComparison.Ordinal) + 7)..];

    [Fact]
    public async Task Forgot_ExistingAccount_IssuesHashedTokenAndNotifiesOnceWithFragmentLink()
    {
        var result = await CreateForgot().HandleAsync(new ForgotPasswordCommand(" M@Exemplo.com "));

        Assert.True(result.IsSuccess);
        var message = Assert.Single(_notifier.Sent);
        Assert.Equal("5511912345678", message.WhatsAppNumber);
        Assert.StartsWith("http://frontend.test/redefinir-senha#token=", message.ResetLink);
        var stored = Assert.Single(_resets.Tokens);
        Assert.Equal(OpaqueToken.Hash(TokenFrom(message.ResetLink)), stored.TokenHash);
        Assert.NotEqual(TokenFrom(message.ResetLink), stored.TokenHash);
        Assert.Equal(Start.AddHours(1), stored.ExpiresAtUtc);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Forgot_UnknownEmail_ReturnsSameSuccessWithoutNotifying()
    {
        var known = await CreateForgot().HandleAsync(new ForgotPasswordCommand("m@exemplo.com"));
        var unknown = await CreateForgot().HandleAsync(new ForgotPasswordCommand("ninguem@exemplo.com"));

        Assert.Equal(known.IsSuccess, unknown.IsSuccess);
        Assert.Single(_notifier.Sent);
        Assert.Single(_resets.Tokens);
    }

    [Fact]
    public async Task Forgot_InactiveAccount_DoesNotNotify()
    {
        typeof(User).GetProperty(nameof(User.IsActive))!.SetValue(_user, false);

        var result = await CreateForgot().HandleAsync(new ForgotPasswordCommand("m@exemplo.com"));

        Assert.True(result.IsSuccess);
        Assert.Empty(_notifier.Sent);
        Assert.Empty(_resets.Tokens);
    }

    [Fact]
    public async Task Forgot_InvalidEmailFormat_ReturnsValidation()
    {
        var result = await CreateForgot().HandleAsync(new ForgotPasswordCommand("sem-arroba"));

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("email", result.Error.Errors.Keys);
    }

    [Fact]
    public async Task Forgot_Twice_InvalidatesThePreviousPendingToken()
    {
        await CreateForgot().HandleAsync(new ForgotPasswordCommand("m@exemplo.com"));
        _time.Now = Start.AddMinutes(1);
        await CreateForgot().HandleAsync(new ForgotPasswordCommand("m@exemplo.com"));

        Assert.Equal(2, _resets.Tokens.Count);
        Assert.NotNull(_resets.Tokens[0].InvalidatedAtUtc);
        Assert.Null(_resets.Tokens[1].InvalidatedAtUtc);

        var oldToken = TokenFrom(_notifier.Sent[0].ResetLink);
        var result = await CreateReset().HandleAsync(new ResetPasswordCommand(oldToken, "Nova-Senha-123"));
        Assert.Contains("token", result.Error.Errors.Keys);
    }

    [Fact]
    public async Task Reset_ValidToken_ChangesPasswordConsumesTokenAndRevokesAllSessions()
    {
        var other = Session.Start(_user.Id, "r1", Start, TimeSpan.FromDays(7));
        var another = Session.Start(_user.Id, "r2", Start, TimeSpan.FromDays(7));
        _sessions.Add(other);
        _sessions.Add(another);
        await CreateForgot().HandleAsync(new ForgotPasswordCommand("m@exemplo.com"));
        var saves = _unitOfWork.SaveChangesCalls;
        var token = TokenFrom(_notifier.Sent.Single().ResetLink);
        _time.Now = Start.AddMinutes(10);

        var result = await CreateReset().HandleAsync(new ResetPasswordCommand(token, "Nova-Senha-123"));

        Assert.True(result.IsSuccess);
        Assert.Equal("hash:Nova-Senha-123", _user.PasswordHash);
        Assert.NotNull(_resets.Tokens.Single().ConsumedAtUtc);
        Assert.NotNull(other.RevokedAtUtc);
        Assert.NotNull(another.RevokedAtUtc);
        Assert.Equal(saves + 1, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Reset_ClearsLockout()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            _user.RegisterFailedLogin(Start, 5, TimeSpan.FromMinutes(15));
        }

        await CreateForgot().HandleAsync(new ForgotPasswordCommand("m@exemplo.com"));
        await CreateReset().HandleAsync(
            new ResetPasswordCommand(TokenFrom(_notifier.Sent.Single().ResetLink), "Nova-Senha-123"));

        Assert.False(_user.IsLockedOut(Start));
        Assert.Equal(0, _user.FailedLoginCount);
    }

    [Fact]
    public async Task Reset_UsedExpiredUnknownOrEmptyToken_ReturnsValidationOnToken()
    {
        await CreateForgot().HandleAsync(new ForgotPasswordCommand("m@exemplo.com"));
        var token = TokenFrom(_notifier.Sent.Single().ResetLink);
        await CreateReset().HandleAsync(new ResetPasswordCommand(token, "Nova-Senha-123"));

        var used = await CreateReset().HandleAsync(new ResetPasswordCommand(token, "Outra-Senha-123"));
        var unknown = await CreateReset().HandleAsync(new ResetPasswordCommand("desconhecido", "Nova-Senha-123"));
        var empty = await CreateReset().HandleAsync(new ResetPasswordCommand("", "Nova-Senha-123"));

        await CreateForgot().HandleAsync(new ForgotPasswordCommand("m@exemplo.com"));
        var fresh = TokenFrom(_notifier.Sent.Last().ResetLink);
        _time.Now = Start.AddHours(2);
        var expired = await CreateReset().HandleAsync(new ResetPasswordCommand(fresh, "Nova-Senha-123"));

        Assert.All(
            new[] { used, unknown, empty, expired },
            result =>
            {
                Assert.Equal(ErrorType.Validation, result.Error.Type);
                Assert.Contains("token", result.Error.Errors.Keys);
            });
        Assert.Equal("hash:Nova-Senha-123", _user.PasswordHash);
    }

    [Theory]
    [InlineData("curta")]
    [InlineData("          ")]
    public async Task Reset_WeakPassword_ReturnsValidationAndKeepsToken(string password)
    {
        await CreateForgot().HandleAsync(new ForgotPasswordCommand("m@exemplo.com"));
        var token = TokenFrom(_notifier.Sent.Single().ResetLink);

        var result = await CreateReset().HandleAsync(new ResetPasswordCommand(token, password));

        Assert.Contains("newPassword", result.Error.Errors.Keys);
        Assert.Null(_resets.Tokens.Single().ConsumedAtUtc);
        Assert.Equal("hash:antiga-senha-123", _user.PasswordHash);
    }

    [Fact]
    public async Task Reset_ConcurrencyConflict_ReturnsTokenValidationError()
    {
        await CreateForgot().HandleAsync(new ForgotPasswordCommand("m@exemplo.com"));
        var token = TokenFrom(_notifier.Sent.Single().ResetLink);
        _unitOfWork.ThrowOnSave = new UptimeX.Application.Abstractions.ConcurrencyConflictException();

        var result = await CreateReset().HandleAsync(new ResetPasswordCommand(token, "Nova-Senha-123"));

        Assert.Contains("token", result.Error.Errors.Keys);
    }
}
