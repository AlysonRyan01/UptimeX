using UptimeX.Application.Auth.Commands.Login;
using UptimeX.Application.Auth.Queries.GetMe;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;

namespace UptimeX.Application.Tests.Auth;

public sealed class LoginAndMeTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private readonly InMemoryUserRepository _users = new();
    private readonly InMemorySessionRepository _sessions = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FixedTimeProvider _time = new(Start);
    private readonly Organization _organization;
    private readonly User _user;

    public LoginAndMeTests()
    {
        _organization = Organization.Create("Acme", Start).Value;
        _user = User.Register(
            _organization.Id,
            "Maria",
            "maria@exemplo.com",
            "5511912345678",
            "hash:Senha-Segura-123",
            Start).Value;
        _users.Add(_organization);
        _users.Add(_user);
    }

    private LoginHandler CreateLoginHandler() =>
        new(_users, _sessions, _hasher, new FakeAccessTokenIssuer(), _unitOfWork, TestAuthOptions.Default(), _time);

    [Fact]
    public async Task Login_Success_CreatesSessionAndResetsCounter()
    {
        _user.RegisterFailedLogin(Start, 5, TimeSpan.FromMinutes(15));

        var result = await CreateLoginHandler().HandleAsync(new LoginCommand(" Maria@Exemplo.com ", "Senha-Segura-123"));

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _user.FailedLoginCount);
        var session = Assert.Single(_sessions.Sessions);
        Assert.Equal(_user.Id, session.UserId);
        Assert.Contains(session.Id.ToString(), result.Value.Result.AccessToken);
        Assert.Equal(_organization.Id, result.Value.Result.User.Organization.Id);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Login_WrongPassword_UnknownEmail_Locked_Inactive_ReturnSameUnauthorizedError()
    {
        var wrongPassword = await CreateLoginHandler().HandleAsync(new LoginCommand("maria@exemplo.com", "errada-errada"));
        var unknown = await CreateLoginHandler().HandleAsync(new LoginCommand("ninguem@exemplo.com", "Senha-Segura-123"));

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await CreateLoginHandler().HandleAsync(new LoginCommand("maria@exemplo.com", "errada-errada"));
        }

        var locked = await CreateLoginHandler().HandleAsync(new LoginCommand("maria@exemplo.com", "Senha-Segura-123"));

        Assert.All(
            new[] { wrongPassword, unknown, locked },
            result =>
            {
                Assert.True(result.IsFailure);
                Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
                Assert.Equal("invalid_credentials", result.Error.Code);
            });
        Assert.Equal(wrongPassword.Error.Message, unknown.Error.Message);
        Assert.Equal(wrongPassword.Error.Message, locked.Error.Message);
        Assert.Empty(_sessions.Sessions);
    }

    [Fact]
    public async Task Login_UnknownEmail_StillSpendsHashingTime()
    {
        await CreateLoginHandler().HandleAsync(new LoginCommand("ninguem@exemplo.com", "Senha-Segura-123"));

        Assert.True(_hasher.HashCalls + _hasher.VerifyCalls > 0);
    }

    [Fact]
    public async Task Login_FiveFailures_LocksAccountForFifteenMinutes()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await CreateLoginHandler().HandleAsync(new LoginCommand("maria@exemplo.com", "errada-errada"));
        }

        Assert.True(_user.IsLockedOut(_time.Now));

        var duringLock = await CreateLoginHandler().HandleAsync(new LoginCommand("maria@exemplo.com", "Senha-Segura-123"));
        Assert.True(duringLock.IsFailure);

        _time.Now = Start.AddMinutes(16);
        var afterLock = await CreateLoginHandler().HandleAsync(new LoginCommand("maria@exemplo.com", "Senha-Segura-123"));
        Assert.True(afterLock.IsSuccess);
        Assert.Equal(0, _user.FailedLoginCount);
    }

    [Fact]
    public async Task Login_InactiveUser_IsDenied()
    {
        typeof(User).GetProperty(nameof(User.IsActive))!.SetValue(_user, false);

        var result = await CreateLoginHandler().HandleAsync(new LoginCommand("maria@exemplo.com", "Senha-Segura-123"));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    [Fact]
    public async Task Login_WhenHashNeedsRehash_RewritesHash()
    {
        typeof(User).GetProperty(nameof(User.PasswordHash))!.SetValue(_user, "old:Senha-Segura-123");

        var result = await CreateLoginHandler().HandleAsync(new LoginCommand("maria@exemplo.com", "Senha-Segura-123"));

        Assert.True(result.IsSuccess);
        Assert.Equal("hash:Senha-Segura-123", _user.PasswordHash);
    }

    [Theory]
    [InlineData("", "x")]
    [InlineData("a@b.com", "")]
    public async Task Login_MissingFields_ReturnsValidation(string email, string password)
    {
        var result = await CreateLoginHandler().HandleAsync(new LoginCommand(email, password));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public async Task GetMe_ReturnsUserAndOrganization()
    {
        var handler = new GetMeHandler(_users, new FakeCurrentUser(_organization.Id, _user.Id));

        var result = await handler.HandleAsync(new GetMeQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal("maria@exemplo.com", result.Value.Email);
        Assert.Equal("5511912345678", result.Value.WhatsAppNumber);
        Assert.Equal("Acme", result.Value.Organization.Name);
    }

    [Fact]
    public async Task GetMe_UnknownUserOrDifferentTenant_ReturnsNotFound()
    {
        var unknown = await new GetMeHandler(_users, new FakeCurrentUser(_organization.Id, Guid.NewGuid()))
            .HandleAsync(new GetMeQuery());
        var otherTenant = await new GetMeHandler(_users, new FakeCurrentUser(Guid.NewGuid(), _user.Id))
            .HandleAsync(new GetMeQuery());

        Assert.Equal(ErrorType.NotFound, unknown.Error.Type);
        Assert.Equal(ErrorType.NotFound, otherTenant.Error.Type);
    }
}
