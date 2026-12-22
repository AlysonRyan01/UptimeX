using System.Net;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Api.IntegrationTests.Monitoring;

namespace UptimeX.Api.IntegrationTests.Isolation;

[Collection("api")]
public sealed class MonitoringIsolationTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task StateHistoryAndListing_AreScopedToTheTenant()
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture);
        var owner = host.ClientFor(Guid.NewGuid());
        var intruder = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(owner, $"{host.Target.BaseUrl}/status/200");
        await host.RunCycleAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/api/v1/endpoints/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/api/v1/endpoints/{id}/checks")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.PostAsync($"/api/v1/endpoints/{id}/checks", null)).StatusCode);

        using var list = await (await intruder.GetAsync("/api/v1/endpoints?state=Online")).ReadJsonDocumentAsync();
        Assert.Empty(list.RootElement.GetProperty("items").EnumerateArray());

        var nonexistent = await intruder.GetAsync($"/api/v1/endpoints/{Guid.NewGuid()}/checks");
        var cross = await intruder.GetAsync($"/api/v1/endpoints/{id}/checks");
        Assert.Equal(nonexistent.StatusCode, cross.StatusCode);
        using var a = await nonexistent.ReadJsonDocumentAsync();
        using var b = await cross.ReadJsonDocumentAsync();
        Assert.Equal(a.RootElement.GetProperty("title").GetString(), b.RootElement.GetProperty("title").GetString());
        Assert.Equal(a.RootElement.GetProperty("detail").GetString(), b.RootElement.GetProperty("detail").GetString());
    }
}
