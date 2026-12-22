using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Application.Auth.Dtos;

namespace UptimeX.Api.IntegrationTests.Auth;

[Collection("api")]
public sealed class RegisterAndLoginTests : IDisposable
{
    private readonly DatabaseFixture _fixture;
    private readonly RealAuthWebApplicationFactory _factory;

    public RegisterAndLoginTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
        _factory = fixture.CreateRealAuthFactory();
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Register_Valid_Returns201WithRefreshCookieAndNoSecretsInBody()
    {
        var client = _factory.CreateClient();
        var body = AuthTestClient.RegisterBody(organizationName: "Acme");

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith("uptimex_rt="));
        var lower = cookie.ToLowerInvariant();
        Assert.Contains("httponly", lower);
        Assert.Contains("samesite=strict", lower);
        Assert.Contains("path=/api/v1/auth", lower);

        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("refresh", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passwordHash", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(AuthTestClient.DefaultPassword, raw);

        var auth = JsonSerializer.Deserialize<AuthResultDto>(raw, HttpJsonExtensions.JsonOptions)!;
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));
        Assert.Equal(900, auth.ExpiresInSeconds);
        Assert.Equal("Acme", auth.User.Organization.Name);
        Assert.Equal("Maria Silva", auth.User.Name);
    }

    [Fact]
    public async Task Register_DuplicateEmailInDifferentCase_Returns409()
    {
        var client = _factory.CreateClient();
        var email = AuthTestClient.UniqueEmail();
        await AuthTestClient.RegisterAsync(client, email);

        var response = await _factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/register",
            AuthTestClient.RegisterBody(email.ToUpperInvariant()));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var document = await response.ReadJsonDocumentAsync();
        Assert.Equal("email_already_registered", document.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Register_InvalidData_Returns400WithErrorsPerField()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/register",
            new { name = "", email = "invalido", whatsAppNumber = "12", password = "curta" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var document = await response.ReadJsonDocumentAsync();
        var errors = document.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("email", out _));
        Assert.True(errors.TryGetProperty("whatsAppNumber", out _));
        Assert.True(errors.TryGetProperty("password", out _));
    }

    [Fact]
    public async Task Login_ValidCredentials_Returns200WithCookie()
    {
        var email = AuthTestClient.UniqueEmail();
        await AuthTestClient.RegisterAsync(_factory.CreateClient(), email);
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = email.ToUpperInvariant(), password = AuthTestClient.DefaultPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith("uptimex_rt="));
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownEmail_ReturnIdentical401()
    {
        var email = AuthTestClient.UniqueEmail();
        await AuthTestClient.RegisterAsync(_factory.CreateClient(), email);

        var wrong = await _factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/login", new { email, password = "senha-errada-123" });
        var unknown = await _factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/login", new { email = AuthTestClient.UniqueEmail(), password = "senha-errada-123" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        using var wrongBody = await wrong.ReadJsonDocumentAsync();
        using var unknownBody = await unknown.ReadJsonDocumentAsync();
        Assert.Equal("invalid_credentials", wrongBody.RootElement.GetProperty("code").GetString());
        Assert.Equal(
            wrongBody.RootElement.GetProperty("detail").GetString(),
            unknownBody.RootElement.GetProperty("detail").GetString());
        Assert.DoesNotContain(wrong.Headers, header => header.Key == "Set-Cookie");
    }

    [Fact]
    public async Task Login_AfterFiveFailures_IsLockedEvenWithCorrectPasswordUntilLockoutEnds()
    {
        var email = AuthTestClient.UniqueEmail();
        await AuthTestClient.RegisterAsync(_factory.CreateClient(), email);
        var client = _factory.CreateClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var failed = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "senha-errada-123" });
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var locked = await client.PostAsJsonAsync(
            "/api/v1/auth/login", new { email, password = AuthTestClient.DefaultPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);

        _factory.Time.Advance(TimeSpan.FromMinutes(16));
        var afterLock = await client.PostAsJsonAsync(
            "/api/v1/auth/login", new { email, password = AuthTestClient.DefaultPassword });
        Assert.Equal(HttpStatusCode.OK, afterLock.StatusCode);
    }

    [Fact]
    public async Task Me_WithToken_ReturnsUserAndWithoutToken401()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());

        var me = await account.Client.GetAsync("/api/v1/auth/me");
        var anonymous = await _factory.CreateClient().GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var user = await me.ReadJsonAsync<UserDto>();
        Assert.Equal(account.Email, user.Email);
        Assert.Equal(account.WhatsAppNumber, user.WhatsAppNumber);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task ProtectedResources_WithoutOrWithTamperedToken_Return401ProblemDetails()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());

        var anonymous = await _factory.CreateClient().GetAsync("/api/v1/endpoints");
        var groups = await _factory.CreateClient().GetAsync("/api/v1/groups");
        var tampered = _factory.CreateClient();
        AuthTestClient.UseBearer(tampered, account.Auth.AccessToken[..^3] + "abc");
        var tamperedResponse = await tampered.GetAsync("/api/v1/endpoints");
        var valid = await account.Client.GetAsync("/api/v1/endpoints");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, groups.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, tamperedResponse.StatusCode);
        Assert.Equal("application/problem+json", anonymous.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
    }

    [Fact]
    public async Task Login_IsRateLimitedPerIp()
    {
        using var limited = _fixture.CreateRealAuthFactory(new Dictionary<string, string?>
        {
            ["RateLimiting:CredentialsPermitLimit"] = "3"
        });
        var client = limited.CreateClient();
        HttpResponseMessage? last = null;

        for (var attempt = 0; attempt < 4; attempt++)
        {
            last = await client.PostAsJsonAsync(
                "/api/v1/auth/login", new { email = AuthTestClient.UniqueEmail(), password = "senha-errada-123" });
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last!.StatusCode);
        Assert.True(last.Headers.Contains("Retry-After"));
        using var document = await last.ReadJsonDocumentAsync();
        Assert.Equal("rate_limited", document.RootElement.GetProperty("code").GetString());
    }
}
