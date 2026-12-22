using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Application.Auth.Dtos;

namespace UptimeX.Api.IntegrationTests.Auth;

[Collection("api")]
public sealed class RefreshAndLogoutTests : IDisposable
{
    private readonly RealAuthWebApplicationFactory _factory;

    public RefreshAndLogoutTests(DatabaseFixture fixture) => _factory = fixture.CreateRealAuthFactory();

    public void Dispose() => _factory.Dispose();

    // Cliente sem cookie jar: o teste controla qual refresh token é enviado.
    private HttpClient NewClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private static string? ReadCookie(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return null;
        }

        var cookie = values.FirstOrDefault(value => value.StartsWith("uptimex_rt=", StringComparison.Ordinal));
        return cookie?.Split(';')[0]["uptimex_rt=".Length..];
    }

    private static Task<HttpResponseMessage> PostWithCookieAsync(HttpClient client, string path, string? cookie)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", $"uptimex_rt={cookie}");
        }

        return client.SendAsync(request);
    }

    private async Task<(AuthResultDto Auth, string Cookie)> RegisterAsync()
    {
        var response = await NewClient().PostAsJsonAsync("/api/v1/auth/register", AuthTestClient.RegisterBody());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync<AuthResultDto>(), ReadCookie(response)!);
    }

    private async Task<HttpStatusCode> ProtectedStatusAsync(string accessToken)
    {
        var client = NewClient();
        AuthTestClient.UseBearer(client, accessToken);
        return (await client.GetAsync("/api/v1/endpoints")).StatusCode;
    }

    [Fact]
    public async Task Refresh_RotatesTokenAndOldCookieStopsWorking()
    {
        var (_, first) = await RegisterAsync();

        var refreshed = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", first);

        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var second = ReadCookie(refreshed);
        Assert.NotNull(second);
        Assert.NotEqual(first, second);
        var auth = await refreshed.ReadJsonAsync<AuthResultDto>();
        Assert.Equal(HttpStatusCode.OK, await ProtectedStatusAsync(auth.AccessToken));

        var reused = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", first);
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
        using var problem = await reused.ReadJsonDocumentAsync();
        Assert.Equal("invalid_refresh_token", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Refresh_WithoutOrWithGarbageCookie_Returns401AndClearsCookie()
    {
        var withoutCookie = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", null);
        var garbage = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", "lixo");

        Assert.Equal(HttpStatusCode.Unauthorized, withoutCookie.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, garbage.StatusCode);
        Assert.Contains(
            garbage.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("uptimex_rt=;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Refresh_ReuseAfterTolerance_RevokesSessionAndCurrentAccessToken()
    {
        var (_, first) = await RegisterAsync();
        var refreshed = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", first);
        var current = await refreshed.ReadJsonAsync<AuthResultDto>();
        var currentCookie = ReadCookie(refreshed)!;
        Assert.Equal(HttpStatusCode.OK, await ProtectedStatusAsync(current.AccessToken));

        _factory.Time.Advance(TimeSpan.FromSeconds(11));
        var reuse = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", first);

        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await ProtectedStatusAsync(current.AccessToken));
        var legitimate = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", currentCookie);
        Assert.Equal(HttpStatusCode.Unauthorized, legitimate.StatusCode);
    }

    [Fact]
    public async Task Refresh_ReuseWithinTolerance_KeepsTheSessionValid()
    {
        var (_, first) = await RegisterAsync();
        var refreshed = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", first);
        var current = await refreshed.ReadJsonAsync<AuthResultDto>();
        var currentCookie = ReadCookie(refreshed)!;

        var race = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", first);

        Assert.Equal(HttpStatusCode.Unauthorized, race.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await ProtectedStatusAsync(current.AccessToken));
        var next = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", currentCookie);
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
    }

    [Fact]
    public async Task Refresh_ConcurrentRequestsWithTheSameCookie_AtMostOneSucceeds()
    {
        var (_, cookie) = await RegisterAsync();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", cookie)));

        var successes = responses.Count(response => response.StatusCode == HttpStatusCode.OK);
        Assert.Equal(1, successes);
        Assert.All(
            responses.Where(response => response.StatusCode != HttpStatusCode.OK),
            response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
    }

    [Fact]
    public async Task Logout_RevokesRefreshAndAccessTokenAndClearsCookie()
    {
        var (auth, cookie) = await RegisterAsync();
        Assert.Equal(HttpStatusCode.OK, await ProtectedStatusAsync(auth.AccessToken));

        var logout = await PostWithCookieAsync(NewClient(), "/api/v1/auth/logout", cookie);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains(
            logout.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("uptimex_rt=;", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.Unauthorized, await ProtectedStatusAsync(auth.AccessToken));
        var refresh = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Logout_IsIdempotentAndWorksWithoutAccessToken()
    {
        var (_, cookie) = await RegisterAsync();

        var first = await PostWithCookieAsync(NewClient(), "/api/v1/auth/logout", cookie);
        var second = await PostWithCookieAsync(NewClient(), "/api/v1/auth/logout", cookie);
        var anonymous = await PostWithCookieAsync(NewClient(), "/api/v1/auth/logout", null);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, anonymous.StatusCode);
    }

    [Fact]
    public async Task Logout_DoesNotAffectAnotherDeviceOfTheSameUser()
    {
        var email = AuthTestClient.UniqueEmail();
        var registered = await NewClient().PostAsJsonAsync(
            "/api/v1/auth/register", AuthTestClient.RegisterBody(email));
        var deviceOne = ReadCookie(registered)!;
        var secondLogin = await NewClient().PostAsJsonAsync(
            "/api/v1/auth/login", new { email, password = AuthTestClient.DefaultPassword });
        var deviceTwo = ReadCookie(secondLogin)!;
        var deviceTwoAuth = await secondLogin.ReadJsonAsync<AuthResultDto>();

        await PostWithCookieAsync(NewClient(), "/api/v1/auth/logout", deviceOne);

        Assert.Equal(HttpStatusCode.OK, await ProtectedStatusAsync(deviceTwoAuth.AccessToken));
        var refresh = await PostWithCookieAsync(NewClient(), "/api/v1/auth/refresh", deviceTwo);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }
}
