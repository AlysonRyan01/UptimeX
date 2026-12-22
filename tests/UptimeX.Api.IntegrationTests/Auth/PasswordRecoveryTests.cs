using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;

namespace UptimeX.Api.IntegrationTests.Auth;

[Collection("api")]
public sealed class PasswordRecoveryTests : IDisposable
{
    private const string NewPassword = "Nova-Senha-456";

    private readonly DatabaseFixture _fixture;
    private readonly RealAuthWebApplicationFactory _factory;

    public PasswordRecoveryTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
        _factory = fixture.CreateRealAuthFactory();
    }

    public void Dispose() => _factory.Dispose();

    private Task<HttpResponseMessage> ForgotAsync(string email) =>
        _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/password/forgot", new { email });

    private Task<HttpResponseMessage> ResetAsync(string? token, string password) =>
        _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/password/reset", new { token, newPassword = password });

    private async Task<(TestAccount Account, string Token)> RequestResetAsync()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        var response = await ForgotAsync(account.Email);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var token = _factory.Notifier.LastTokenFor(account.WhatsAppNumber);
        Assert.False(string.IsNullOrEmpty(token));
        return (account, token!);
    }

    [Fact]
    public async Task Forgot_ExistingAndUnknownEmail_ReturnIdenticalResponses()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());

        var existing = await ForgotAsync(account.Email);
        var unknown = await ForgotAsync(AuthTestClient.UniqueEmail());

        Assert.Equal(HttpStatusCode.Accepted, existing.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Equal(await existing.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
        Assert.Equal(existing.Content.Headers.ContentLength, unknown.Content.Headers.ContentLength);
    }

    [Fact]
    public async Task Forgot_SendsMessageOnlyForTheExistingAccountToItsWhatsAppNumber()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        var before = _factory.Notifier.Messages.Count;

        await ForgotAsync(AuthTestClient.UniqueEmail());
        Assert.Equal(before, _factory.Notifier.Messages.Count);

        await ForgotAsync(account.Email);

        var message = Assert.Single(_factory.Notifier.Messages.Skip(before));
        Assert.Equal(account.WhatsAppNumber, message.WhatsAppNumber);
        Assert.StartsWith("http://frontend.test/redefinir-senha#token=", message.ResetLink);
        Assert.DoesNotContain("?token", message.ResetLink);
    }

    [Fact]
    public async Task Forgot_ResponseTimeDoesNotRevealWhetherTheAccountExists()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        await ForgotAsync(account.Email);
        await ForgotAsync(AuthTestClient.UniqueEmail());

        async Task<double> AverageMillisecondsAsync(Func<string> email)
        {
            var stopwatch = Stopwatch.StartNew();
            for (var attempt = 0; attempt < 8; attempt++)
            {
                await ForgotAsync(email());
            }

            return stopwatch.Elapsed.TotalMilliseconds / 8;
        }

        var existing = await AverageMillisecondsAsync(() => account.Email);
        var unknown = await AverageMillisecondsAsync(AuthTestClient.UniqueEmail);

        // Margem folgada: o objetivo é barrar diferenças grosseiras (ex.: envio síncrono).
        Assert.True(Math.Abs(existing - unknown) < 250, $"existente={existing:F0}ms desconhecido={unknown:F0}ms");
    }

    [Fact]
    public async Task Forgot_InvalidEmailFormat_Returns400()
    {
        var response = await ForgotAsync("sem-arroba");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Reset_Works_NewPasswordLogsInAndOldPasswordDoesNot()
    {
        var (account, token) = await RequestResetAsync();

        var reset = await ResetAsync(token, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        var newLogin = await _factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/login", new { email = account.Email, password = NewPassword });
        var oldLogin = await _factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/login", new { email = account.Email, password = AuthTestClient.DefaultPassword });
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
    }

    [Fact]
    public async Task Reset_RevokesOldSessionsAndAccessTokens()
    {
        var (account, token) = await RequestResetAsync();
        Assert.Equal(HttpStatusCode.OK, (await account.Client.GetAsync("/api/v1/endpoints")).StatusCode);

        await ResetAsync(token, NewPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, (await account.Client.GetAsync("/api/v1/endpoints")).StatusCode);
    }

    [Fact]
    public async Task Reset_SecondUseOfTheSameToken_Returns400OnTokenField()
    {
        var (_, token) = await RequestResetAsync();
        await ResetAsync(token, NewPassword);

        var again = await ResetAsync(token, "Outra-Senha-789");

        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        using var problem = await again.ReadJsonDocumentAsync();
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("token", out _));
    }

    [Fact]
    public async Task Reset_ExpiredToken_Returns400()
    {
        var (_, token) = await RequestResetAsync();
        _factory.Time.Advance(TimeSpan.FromMinutes(61));

        var response = await ResetAsync(token, NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = await response.ReadJsonDocumentAsync();
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("token", out _));
    }

    [Fact]
    public async Task Reset_TokenReplacedByANewRequest_Returns400ButTheNewOneWorks()
    {
        var (account, firstToken) = await RequestResetAsync();
        await ForgotAsync(account.Email);
        var secondToken = _factory.Notifier.LastTokenFor(account.WhatsAppNumber)!;
        Assert.NotEqual(firstToken, secondToken);

        var first = await ResetAsync(firstToken, NewPassword);
        var second = await ResetAsync(secondToken, NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
    }

    [Fact]
    public async Task Reset_UnknownTokenAndWeakPassword_Return400()
    {
        var (_, token) = await RequestResetAsync();

        var unknown = await ResetAsync("token-inexistente", NewPassword);
        var weak = await ResetAsync(token, "curta");

        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        using var problem = await weak.ReadJsonDocumentAsync();
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("newPassword", out _));
        // A senha fraca não consome o token.
        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(token, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Reset_ClearsAccountLockout()
    {
        var (account, token) = await RequestResetAsync();
        var client = _factory.CreateClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await client.PostAsJsonAsync("/api/v1/auth/login", new { email = account.Email, password = "errada-errada-1" });
        }

        await ResetAsync(token, NewPassword);

        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login", new { email = account.Email, password = NewPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Recovery_IsRateLimitedPerIp()
    {
        using var limited = _fixture.CreateRealAuthFactory(new Dictionary<string, string?>
        {
            ["RateLimiting:RecoveryPermitLimit"] = "3"
        });
        var client = limited.CreateClient();
        HttpResponseMessage? last = null;

        for (var attempt = 0; attempt < 4; attempt++)
        {
            last = await client.PostAsJsonAsync(
                "/api/v1/auth/password/forgot", new { email = AuthTestClient.UniqueEmail() });
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last!.StatusCode);
        using var problem = await last.ReadJsonDocumentAsync();
        Assert.Equal("rate_limited", problem.RootElement.GetProperty("code").GetString());
    }
}
