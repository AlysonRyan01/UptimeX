using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Dashboard;

[Collection("api")]
public sealed class DashboardSessionTests : IDisposable
{
    private readonly RealAuthWebApplicationFactory _factory;

    public DashboardSessionTests(DatabaseFixture fixture) => _factory = fixture.CreateRealAuthFactory();

    public void Dispose() => _factory.Dispose();

    private static Task<bool> ClosedWithin(DashboardListener listener, int seconds) =>
        MonitoringTestHost.WaitForAsync(() => Task.FromResult(listener.IsClosed), seconds);

    [Fact]
    public async Task Logout_ClosesTheConnection_Within5Seconds()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        await using var listener = await DashboardListener.ConnectAsync(_factory, accessToken: account.Auth.AccessToken);
        Assert.False(listener.IsClosed);

        Assert.True((await account.Client.PostAsync("/api/v1/auth/logout", null)).IsSuccessStatusCode);

        Assert.True(await ClosedWithin(listener, 5));
    }

    [Fact]
    public async Task PasswordReset_RevokesTheSession_AndClosesTheConnection()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        await using var listener = await DashboardListener.ConnectAsync(_factory, accessToken: account.Auth.AccessToken);
        var anonymous = _factory.CreateClient();
        Assert.True((await anonymous.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = account.Email }))
            .IsSuccessStatusCode);
        Assert.True(await MonitoringTestHost.WaitForAsync(
            () => Task.FromResult(_factory.Notifier.LastTokenFor(account.WhatsAppNumber) is not null), 10));

        Assert.True((await anonymous.PostAsJsonAsync("/api/v1/auth/password/reset", new
        {
            token = _factory.Notifier.LastTokenFor(account.WhatsAppNumber),
            newPassword = "Outra-Senha-456"
        })).IsSuccessStatusCode);

        Assert.True(await ClosedWithin(listener, 5));
    }

    [Fact]
    public async Task ExpiredSession_ClosesTheConnection()
    {
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        await using var listener = await DashboardListener.ConnectAsync(_factory, accessToken: account.Auth.AccessToken);

        _factory.Time.Advance(TimeSpan.FromDays(8));

        Assert.True(await ClosedWithin(listener, 5));
    }

    [Fact]
    public async Task ExpiredAccessToken_ClosesTheConnection()
    {
        // Emite o token no passado para que ele vença poucos segundos depois de conectar.
        _factory.Time.Advance(TimeSpan.FromSeconds(-(15 * 60 - 8)));
        var account = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        _factory.Time.Advance(TimeSpan.FromSeconds(15 * 60 - 8));
        await using var listener = await DashboardListener.ConnectAsync(_factory, accessToken: account.Auth.AccessToken);
        Assert.False(listener.IsClosed);

        Assert.True(await ClosedWithin(listener, 20));
    }
}
