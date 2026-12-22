using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using UptimeX.Application.Auth.Dtos;

namespace UptimeX.Api.IntegrationTests.Infrastructure;

public sealed record TestAccount(
    HttpClient Client,
    string Email,
    string Password,
    string WhatsAppNumber,
    AuthResultDto Auth)
{
    public Guid OrganizationId => Auth.User.Organization.Id;

    public Guid UserId => Auth.User.Id;
}

public static class AuthTestClient
{
    public const string DefaultPassword = "Senha-Segura-123";

    public static string UniqueEmail() => $"user-{Guid.NewGuid():N}@exemplo.com";

    public static string UniqueWhatsApp() => "55119" + Random.Shared.NextInt64(10_000_000, 99_999_999);

    public static object RegisterBody(
        string? email = null,
        string? password = null,
        string? whatsApp = null,
        string? name = "Maria Silva",
        string? organizationName = null) => new
        {
            name,
            email = email ?? UniqueEmail(),
            whatsAppNumber = whatsApp ?? UniqueWhatsApp(),
            password = password ?? DefaultPassword,
            organizationName
        };

    public static async Task<TestAccount> RegisterAsync(
        HttpClient client,
        string? email = null,
        string? password = null,
        string? whatsApp = null)
    {
        email ??= UniqueEmail();
        password ??= DefaultPassword;
        whatsApp ??= UniqueWhatsApp();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            RegisterBody(email, password, whatsApp));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var auth = await response.ReadJsonAsync<AuthResultDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return new TestAccount(client, email, password, whatsApp, auth);
    }

    public static async Task<AuthResultDto> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var auth = await response.ReadJsonAsync<AuthResultDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return auth;
    }

    public static Task<HttpResponseMessage> RefreshAsync(HttpClient client) =>
        client.PostAsync("/api/v1/auth/refresh", content: null);

    public static void UseBearer(HttpClient client, string accessToken) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
}
