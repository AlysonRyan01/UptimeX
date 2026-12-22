using UptimeX.Application.Auth;
using UptimeX.Application.Auth.Commands.Logout;
using UptimeX.Application.Auth.Commands.Refresh;
using UptimeX.Application.Tests.Fakes;
using UptimeX.Domain.Common;
using UptimeX.Domain.Entities;

namespace UptimeX.Application.Tests.Auth;

public sealed class RefreshAndLogoutTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private readonly InMemoryUserRepository _users = new();
    private readonly InMemorySessionRepository _sessions = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FixedTimeProvider _time = new(Start);
    private readonly User _user;
    private readonly Session _session;
    private readonly string _refreshToken = OpaqueToken.Generate();

    public RefreshAndLogoutTests()
    {
        var organization = Organization.Create("Acme", Start).Value;
        _user = User.Register(organization.Id, "Maria", "m@exemplo.com", "5511912345678", "hash", Start).Value;
        _users.Add(organization);
        _users.Add(_user);
        _session = Session.Start(_user.Id, OpaqueToken.Hash(_refreshToken), Start, TimeSpan.FromDays(7));
        _sessions.Add(_session);
    }

    private RefreshHandler CreateRefresh() =>
        new(_sessions, _users, new FakeAccessTokenIssuer(), _unitOfWork, TestAuthOptions.Default(), _time);

    private LogoutHandler CreateLogout() => new(_sessions, _unitOfWork, _time);

    [Fact]
    public async Task Refresh_ValidToken_RotatesAndSavesOnce()
    {
        _time.Now = Start.AddMinutes(30);

        var result = await CreateRefresh().HandleAsync(new RefreshCommand(_refreshToken));

        Assert.True(result.IsSuccess);
        Assert.NotEqual(_refreshToken, result.Value.RefreshToken);
        Assert.Contains(_session.Id.ToString(), result.Value.Result.AccessToken);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
        Assert.Equal(2, _session.RefreshTokens.Count);
        Assert.Equal(_session.ExpiresAtUtc, result.Value.RefreshExpiresAtUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("token-desconhecido")]
    public async Task Refresh_MissingOrUnknownToken_ReturnsUniformUnauthorized(string? token)
    {
        var result = await CreateRefresh().HandleAsync(new RefreshCommand(token));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        Assert.Equal("invalid_refresh_token", result.Error.Code);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Refresh_ReusedTokenAfterTolerance_RevokesSessionAndPersistsIt()
    {
        await CreateRefresh().HandleAsync(new RefreshCommand(_refreshToken));
        _time.Now = Start.AddSeconds(30);

        var result = await CreateRefresh().HandleAsync(new RefreshCommand(_refreshToken));

        Assert.Equal("invalid_refresh_token", result.Error.Code);
        Assert.NotNull(_session.RevokedAtUtc);
        Assert.Equal(2, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Refresh_ReusedTokenWithinTolerance_KeepsSessionActive()
    {
        await CreateRefresh().HandleAsync(new RefreshCommand(_refreshToken));
        _time.Now = Start.AddSeconds(5);

        var result = await CreateRefresh().HandleAsync(new RefreshCommand(_refreshToken));

        Assert.True(result.IsFailure);
        Assert.Null(_session.RevokedAtUtc);
    }

    [Fact]
    public async Task Refresh_ConcurrencyConflict_ReturnsUnauthorized()
    {
        _unitOfWork.ThrowOnSave = new UptimeX.Application.Abstractions.ConcurrencyConflictException();

        var result = await CreateRefresh().HandleAsync(new RefreshCommand(_refreshToken));

        Assert.Equal("invalid_refresh_token", result.Error.Code);
    }

    [Fact]
    public async Task Refresh_InactiveUser_IsDenied()
    {
        typeof(User).GetProperty(nameof(User.IsActive))!.SetValue(_user, false);

        var result = await CreateRefresh().HandleAsync(new RefreshCommand(_refreshToken));

        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    [Fact]
    public async Task Logout_RevokesOnlyTheCurrentSession()
    {
        var otherToken = OpaqueToken.Generate();
        var other = Session.Start(_user.Id, OpaqueToken.Hash(otherToken), Start, TimeSpan.FromDays(7));
        _sessions.Add(other);

        var result = await CreateLogout().HandleAsync(new LogoutCommand(_refreshToken));

        Assert.True(result.IsSuccess);
        Assert.NotNull(_session.RevokedAtUtc);
        Assert.Null(other.RevokedAtUtc);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("desconhecido")]
    public async Task Logout_WithoutValidToken_IsIdempotentSuccess(string? token)
    {
        var result = await CreateLogout().HandleAsync(new LogoutCommand(token));

        Assert.True(result.IsSuccess);
        Assert.Null(_session.RevokedAtUtc);
        Assert.Equal(0, _unitOfWork.SaveChangesCalls);
    }

    [Fact]
    public async Task Logout_Twice_KeepsOriginalRevocationAndSucceeds()
    {
        await CreateLogout().HandleAsync(new LogoutCommand(_refreshToken));
        var firstRevocation = _session.RevokedAtUtc;
        _time.Now = Start.AddMinutes(5);

        var second = await CreateLogout().HandleAsync(new LogoutCommand(_refreshToken));

        Assert.True(second.IsSuccess);
        Assert.Equal(firstRevocation, _session.RevokedAtUtc);
        Assert.Equal(1, _unitOfWork.SaveChangesCalls);
    }
}
