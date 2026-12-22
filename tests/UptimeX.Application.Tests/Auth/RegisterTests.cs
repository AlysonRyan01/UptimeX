using UptimeX.Application.Auth.Commands.Register;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;

namespace UptimeX.Application.Tests.Auth;

public sealed class RegisterTests
{
    private readonly InMemoryUserRepository _users = new();
    private readonly InMemorySessionRepository _sessions = new();
    private readonly FakePasswordHasher _hasher = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FixedTimeProvider _time = new(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));

    private RegisterHandler CreateHandler() =>
        new(
            new RegisterValidator(),
            _users,
            _sessions,
            _hasher,
            new FakeAccessTokenIssuer(),
            _unitOfWork,
            TestAuthOptions.Default(),
            _time);

    private static RegisterCommand ValidCommand(string email = "maria@exemplo.com", string? organizationName = null) =>
        new("Maria Silva", email, "+55 11 91234-5678", "Senha-Segura-123", organizationName);

    [Fact]
    public async Task Handle_Success_CreatesOrganizationUserSessionAndSavesOnce()
    {
        var result = await CreateHandler().HandleAsync(ValidCommand());

        Assert.True(result.IsSuccess);
        var organization = Assert.Single(_users.Organizations);
        var user = Assert.Single(_users.Users);
        var session = Assert.Single(_sessions.Sessions);
        Assert.Equal("Maria Silva", organization.Name);
        Assert.Equal(organization.Id, user.OrganizationId);
        Assert.Equal("5511912345678", user.WhatsAppNumber);
        Assert.Equal("hash:Senha-Segura-123", user.PasswordHash);
        Assert.Equal(user.Id, session.UserId);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);

        var auth = result.Value;
        Assert.Contains(session.Id.ToString(), auth.Result.AccessToken);
        Assert.Equal(900, auth.Result.ExpiresInSeconds);
        Assert.Equal(user.Id, auth.Result.User.Id);
        Assert.Equal(organization.Id, auth.Result.User.Organization.Id);
        Assert.False(string.IsNullOrWhiteSpace(auth.RefreshToken));
        Assert.Equal(session.ExpiresAtUtc, auth.RefreshExpiresAtUtc);
    }

    [Fact]
    public async Task Handle_StoresOnlyTheHashOfTheRefreshToken()
    {
        var result = await CreateHandler().HandleAsync(ValidCommand());

        var stored = _sessions.Sessions.Single().RefreshTokens.Single();
        Assert.NotEqual(result.Value.RefreshToken, stored.TokenHash);
        Assert.Equal(UptimeX.Application.Auth.OpaqueToken.Hash(result.Value.RefreshToken), stored.TokenHash);
    }

    [Fact]
    public async Task Handle_WithOrganizationName_UsesIt()
    {
        await CreateHandler().HandleAsync(ValidCommand(organizationName: "  Acme  "));

        Assert.Equal("Acme", _users.Organizations.Single().Name);
    }

    [Fact]
    public async Task Handle_DuplicateEmailInAnyCasing_ReturnsConflictAndCreatesNothing()
    {
        await CreateHandler().HandleAsync(ValidCommand("maria@exemplo.com"));
        var saveCalls = _unitOfWork.SaveChangesCalls;

        var result = await CreateHandler().HandleAsync(ValidCommand("  MARIA@Exemplo.COM "));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        Assert.Equal("email_already_registered", result.Error.Code);
        Assert.Single(_users.Users);
        Assert.Single(_users.Organizations);
        Assert.Equal(saveCalls, _unitOfWork.SaveChangesCalls);
    }

    [Theory]
    [InlineData("curta")]
    [InlineData("         ")]
    [InlineData("")]
    public async Task Handle_InvalidPassword_ReturnsValidationOnPassword(string password)
    {
        var command = ValidCommand() with { Password = password };

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("password", result.Error.Errors.Keys);
        Assert.Empty(_users.Users);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
        Assert.Equal(0, _hasher.HashCalls);
    }

    [Fact]
    public async Task Handle_PasswordLimits_AcceptsTenAndRejectsOver128()
    {
        var ten = await CreateHandler().HandleAsync(ValidCommand() with { Password = "1234567890" });
        var tooLong = await CreateHandler().HandleAsync(
            ValidCommand("outro@exemplo.com") with { Password = new string('a', 129) });

        Assert.True(ten.IsSuccess);
        Assert.True(tooLong.IsFailure);
        Assert.Contains("password", tooLong.Error.Errors.Keys);
    }

    [Fact]
    public async Task Handle_InvalidWhatsAppAndEmail_ReturnsFieldErrors()
    {
        var command = new RegisterCommand("Maria", "invalido", "12", "Senha-Segura-123", null);

        var result = await CreateHandler().HandleAsync(command);

        Assert.True(result.IsFailure);
        Assert.Contains("email", result.Error.Errors.Keys);
        Assert.Contains("whatsAppNumber", result.Error.Errors.Keys);
        Assert.Empty(_users.Users);
    }

    [Fact]
    public async Task Handle_UniqueViolationOnSave_ReturnsConflict()
    {
        _unitOfWork.ThrowOnSave = new UptimeX.Application.Abstractions.UniqueConstraintViolationException("UX_Users_NormalizedEmail");

        var result = await CreateHandler().HandleAsync(ValidCommand());

        Assert.True(result.IsFailure);
        Assert.Equal("email_already_registered", result.Error.Code);
    }
}
