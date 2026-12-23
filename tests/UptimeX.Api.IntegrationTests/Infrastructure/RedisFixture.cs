using Testcontainers.Redis;

namespace UptimeX.Api.IntegrationTests.Infrastructure;

/// <summary>Um Redis real em container, usado como backplane do SignalR nos testes do dashboard.</summary>
public sealed class RedisFixture : IAsyncLifetime
{
    private readonly RedisContainer _container = new RedisBuilder("redis:7-alpine").Build();

    public string ConnectionString => _container.GetConnectionString();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}
