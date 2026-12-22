using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Application.Endpoints.Dtos;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Infrastructure.Persistence;
using UptimeX.Shared;

namespace UptimeX.Api.IntegrationTests.Endpoints;

[Collection("api")]
public sealed class EndpointsScaleTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task SearchAndFilter_FirstPageWithThousandEndpoints_IsUnderFiveSeconds()
    {
        var tenantId = Guid.NewGuid();
        var client = fixture.CreateClient(tenantId);
        var groupId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var group = EndpointGroup.Create(tenantId, "Carga", null, now).Value;
            SetId(group, groupId);
            dbContext.EndpointGroups.Add(group);

            var endpoints = Enumerable.Range(1, 1000)
                .Select(index =>
                {
                    var isTarget = index == 777;
                    var result = Endpoint.Create(
                        tenantId,
                        isTarget ? "Pagamento Especial" : $"Endpoint {index:D4}",
                        isTarget
                            ? "https://pagamento-especial.example.com/health"
                            : $"https://service-{index:D4}.example.com/health",
                        EndpointHttpMethod.GET,
                        300,
                        30,
                        [200],
                        index % 2 == 0,
                        index % 3 == 0 ? groupId : null,
                        now);
                    Assert.True(result.IsSuccess);
                    return result.Value;
                })
                .ToList();

            dbContext.Endpoints.AddRange(endpoints);
            await dbContext.SaveChangesAsync();
        }

        var stopwatch = Stopwatch.StartNew();

        var searchResponse = await client.GetAsync(
            "/api/v1/endpoints?search=pagamento%20especial&page=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, searchResponse.StatusCode);
        var searchPage = await searchResponse.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.Equal(1, searchPage.TotalItems);
        Assert.Equal("Pagamento Especial", searchPage.Items.Single().Name);

        var filterResponse = await client.GetAsync(
            $"/api/v1/endpoints?groupId={groupId}&isActive=true&page=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, filterResponse.StatusCode);
        var filterPage = await filterResponse.ReadJsonAsync<PagedResult<EndpointDto>>();
        Assert.True(filterPage.TotalItems > 0);
        Assert.True(filterPage.TotalItems < 1000);
        Assert.Equal(20, filterPage.Items.Count);
        Assert.All(filterPage.Items, item => Assert.True(item.IsActive));
        Assert.All(filterPage.Items, item => Assert.Equal(groupId, item.Group?.Id));

        stopwatch.Stop();
        Assert.True(
            stopwatch.Elapsed < TimeSpan.FromSeconds(5),
            $"Busca e filtro levaram {stopwatch.Elapsed.TotalSeconds:F2}s (limite: 5s).");
    }

    private static void SetId(EndpointGroup group, Guid id)
    {
        var property = typeof(EndpointGroup).GetProperty(nameof(EndpointGroup.Id));
        Assert.NotNull(property);
        property!.SetValue(group, id);
    }
}
