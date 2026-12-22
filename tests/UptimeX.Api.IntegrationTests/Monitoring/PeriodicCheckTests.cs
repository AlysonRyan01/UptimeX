using System.Net;
using System.Net.Http.Json;
using UptimeX.Api.IntegrationTests.Infrastructure;

namespace UptimeX.Api.IntegrationTests.Monitoring;

[Collection("api")]
public sealed class PeriodicCheckTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task DueEndpoint_IsCheckedOnce_AndStoresStatusAndResponseTime()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");

        Assert.Equal(1, await host.RunCycleAsync());
        Assert.Equal(0, await host.RunCycleAsync()); // ainda não venceu: sem duplicata

        Assert.Equal(1, await host.CountChecksAsync(id));
        using var history = await host.GetChecksAsync(client, id);
        var item = history.RootElement.GetProperty("items")[0];
        Assert.True(item.GetProperty("isSuccess").GetBoolean());
        Assert.Equal(200, item.GetProperty("statusCode").GetInt32());
        Assert.Equal("Automatic", item.GetProperty("origin").GetString());
        Assert.True(item.GetProperty("responseTimeMs").GetInt32() >= 0);
    }

    [Fact]
    public async Task InactiveAndDeletedEndpoints_AreNeverChecked()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var inactive = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", active: false);
        var deleted = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200");
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/endpoints/{deleted}")).StatusCode);

        Assert.Equal(0, await host.RunCycleAsync());
        Assert.Equal(0, host.Target.Hits);
        Assert.Equal(0, await host.CountChecksAsync(inactive));
        Assert.Equal(0, await host.CountChecksAsync(deleted));
    }

    [Fact]
    public async Task UnexpectedStatusCode_IsFailureWithMessage()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/500");

        await host.RunCycleAsync();

        using var history = await host.GetChecksAsync(client, id);
        var item = history.RootElement.GetProperty("items")[0];
        Assert.False(item.GetProperty("isSuccess").GetBoolean());
        Assert.Equal("UnexpectedStatusCode", item.GetProperty("failureCategory").GetString());
        Assert.Equal(500, item.GetProperty("statusCode").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("failureMessage").GetString()));
    }

    [Fact]
    public async Task Redirect_IsNotFollowed_AndEvaluatedAsReceived()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/redirect");

        await host.RunCycleAsync();

        using var history = await host.GetChecksAsync(client, id);
        var item = history.RootElement.GetProperty("items")[0];
        Assert.Equal(302, item.GetProperty("statusCode").GetInt32());
        Assert.False(item.GetProperty("isSuccess").GetBoolean());
        Assert.Equal(1, host.Target.Hits); // só a requisição original
    }

    [Fact]
    public async Task RedirectCode_CanBeExpected()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/redirect", expected: [302]);

        await host.RunCycleAsync();

        using var history = await host.GetChecksAsync(client, id);
        Assert.True(history.RootElement.GetProperty("items")[0].GetProperty("isSuccess").GetBoolean());
    }

    [Fact]
    public async Task SlowTarget_FailsWithTimeoutWithinConfiguredLimit()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/slow/5000", timeoutSeconds: 1);

        var started = DateTimeOffset.UtcNow;
        await host.RunCycleAsync();
        var elapsed = DateTimeOffset.UtcNow - started;

        Assert.True(elapsed < TimeSpan.FromSeconds(4), $"Demorou {elapsed}");
        using var history = await host.GetChecksAsync(client, id);
        Assert.Equal("Timeout", history.RootElement.GetProperty("items")[0].GetProperty("failureCategory").GetString());
    }

    [Fact]
    public async Task UnreachableTarget_FailsWithConnectionCategory()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, "http://127.0.0.1:1/health");

        await host.RunCycleAsync();

        using var history = await host.GetChecksAsync(client, id);
        Assert.Equal("ConnectionFailed", history.RootElement.GetProperty("items")[0].GetProperty("failureCategory").GetString());
    }

    [Fact]
    public async Task LargeBody_DoesNotAffectResult()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/big");

        await host.RunCycleAsync();

        using var history = await host.GetChecksAsync(client, id);
        Assert.True(history.RootElement.GetProperty("items")[0].GetProperty("isSuccess").GetBoolean());
    }

    [Fact]
    public async Task PostMethod_IsSentWithConfiguredMethod()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, $"{host.Target.BaseUrl}/status/200", method: "POST");

        await host.RunCycleAsync();

        using var history = await host.GetChecksAsync(client, id);
        Assert.True(history.RootElement.GetProperty("items")[0].GetProperty("isSuccess").GetBoolean());
    }
}
