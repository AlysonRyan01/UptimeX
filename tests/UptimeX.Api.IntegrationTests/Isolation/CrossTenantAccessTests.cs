using System.Net;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Application.EndpointGroups.Dtos;
using UptimeX.Application.Endpoints.Dtos;

namespace UptimeX.Api.IntegrationTests.Isolation;

[Collection("api")]
public sealed class CrossTenantAccessTests : IDisposable
{
    private readonly RealAuthWebApplicationFactory _factory;

    public CrossTenantAccessTests(DatabaseFixture fixture) => _factory = fixture.CreateRealAuthFactory();

    public void Dispose() => _factory.Dispose();

    private static object EndpointBody(string name, Guid? groupId = null) => new
    {
        name,
        url = "https://api.exemplo.com/health",
        method = "GET",
        intervalSeconds = 300,
        timeoutSeconds = 30,
        expectedStatusCodes = new[] { 200 },
        isActive = true,
        groupId
    };

    private async Task<(TestAccount A, TestAccount B, EndpointDto EndpointOfA, GroupDto GroupOfA)> ArrangeAsync()
    {
        var a = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        var b = await AuthTestClient.RegisterAsync(_factory.CreateClient());
        Assert.NotEqual(a.OrganizationId, b.OrganizationId);

        var group = await (await a.Client.PostJsonAsync("/api/v1/groups", new { name = "Grupo de A" }))
            .ReadJsonAsync<GroupDto>();
        var endpoint = await (await a.Client.PostJsonAsync("/api/v1/endpoints", EndpointBody("Endpoint de A")))
            .ReadJsonAsync<EndpointDto>();
        return (a, b, endpoint, group);
    }

    private static async Task<string> ProblemFingerprintAsync(HttpResponseMessage response)
    {
        using var document = await response.ReadJsonDocumentAsync();
        var root = document.RootElement;
        return $"{(int)response.StatusCode}|{root.GetProperty("title").GetString()}|{root.GetProperty("detail").GetString()}";
    }

    [Fact]
    public async Task Lists_NeverIncludeAnotherTenantsData()
    {
        var (a, b, endpoint, group) = await ArrangeAsync();

        var endpoints = await (await b.Client.GetAsync("/api/v1/endpoints")).ReadJsonAsync<System.Text.Json.JsonElement>();
        var groups = await (await b.Client.GetAsync("/api/v1/groups")).ReadJsonAsync<System.Text.Json.JsonElement>();

        Assert.DoesNotContain(endpoint.Id.ToString(), endpoints.ToString());
        Assert.DoesNotContain(group.Id.ToString(), groups.ToString());
        Assert.Equal(0, endpoints.GetProperty("totalItems").GetInt32());

        var own = await (await a.Client.GetAsync("/api/v1/endpoints")).ReadJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(1, own.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task ForeignAccess_ToEveryEndpointOperation_IsIdenticalToNonExistentId()
    {
        var (a, b, endpoint, _) = await ArrangeAsync();
        var missing = Guid.NewGuid();

        async Task<(string Foreign, string Missing)> Compare(Func<Guid, Task<HttpResponseMessage>> call)
        {
            var foreign = await call(endpoint.Id);
            var none = await call(missing);
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
            return (await ProblemFingerprintAsync(foreign), await ProblemFingerprintAsync(none));
        }

        var results = new[]
        {
            await Compare(id => b.Client.GetAsync($"/api/v1/endpoints/{id}")),
            await Compare(id => b.Client.PutJsonAsync($"/api/v1/endpoints/{id}", EndpointBody("Invasor"))),
            await Compare(id => b.Client.PatchJsonAsync($"/api/v1/endpoints/{id}/status", new { isActive = false })),
            await Compare(id => b.Client.DeleteAsync($"/api/v1/endpoints/{id}"))
        };

        Assert.All(results, pair => Assert.Equal(pair.Missing, pair.Foreign));

        // O dono continua com o recurso intacto.
        var stillThere = await a.Client.GetAsync($"/api/v1/endpoints/{endpoint.Id}");
        Assert.Equal(HttpStatusCode.OK, stillThere.StatusCode);
        var fetched = await stillThere.ReadJsonAsync<EndpointDto>();
        Assert.Equal("Endpoint de A", fetched.Name);
        Assert.True(fetched.IsActive);
    }

    [Fact]
    public async Task ForeignAccess_ToEveryGroupOperation_IsIdenticalToNonExistentId()
    {
        var (a, b, _, group) = await ArrangeAsync();
        var missing = Guid.NewGuid();

        async Task<(string Foreign, string Missing)> Compare(Func<Guid, Task<HttpResponseMessage>> call)
        {
            var foreign = await call(group.Id);
            var none = await call(missing);
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
            return (await ProblemFingerprintAsync(foreign), await ProblemFingerprintAsync(none));
        }

        var results = new[]
        {
            await Compare(id => b.Client.PutJsonAsync($"/api/v1/groups/{id}", new { name = "Invasor" })),
            await Compare(id => b.Client.DeleteAsync($"/api/v1/groups/{id}"))
        };

        Assert.All(results, pair => Assert.Equal(pair.Missing, pair.Foreign));

        var groups = await (await a.Client.GetAsync("/api/v1/groups")).ReadJsonAsync<System.Text.Json.JsonElement>();
        Assert.Contains("Grupo de A", groups.ToString());
    }

    [Fact]
    public async Task AssigningAForeignGroup_ReturnsTheSameValidationErrorAsAMissingGroup()
    {
        var (_, b, _, group) = await ArrangeAsync();

        var foreign = await b.Client.PostJsonAsync("/api/v1/endpoints", EndpointBody("Meu", group.Id));
        var missing = await b.Client.PostJsonAsync("/api/v1/endpoints", EndpointBody("Meu", Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(await ProblemFingerprintAsync(missing), await ProblemFingerprintAsync(foreign));
    }

    [Fact]
    public async Task SameNameAndUrl_InDifferentTenants_AreIndependent()
    {
        var (a, b, _, _) = await ArrangeAsync();

        var created = await b.Client.PostJsonAsync("/api/v1/endpoints", EndpointBody("Endpoint de A"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(a);
    }
}
