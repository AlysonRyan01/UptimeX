using Testcontainers.RabbitMq;

namespace UptimeX.Api.IntegrationTests.Infrastructure;

/// <summary>Um RabbitMQ real em container, compartilhado pelos testes de notificação (cada host usa sua própria fila).</summary>
public sealed class RabbitMqFixture : IAsyncLifetime
{
    private readonly RabbitMqContainer _container = new RabbitMqBuilder("rabbitmq:3.13-alpine")
        .WithUsername("uptimex")
        .WithPassword("uptimex")
        .Build();

    public string Host => _container.Hostname;

    public int Port => _container.GetMappedPublicPort(5672);

    public string User => "uptimex";

    public string Password => "uptimex";

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>Configurações que ligam o pipeline de notificações do host de teste com uma fila exclusiva.</summary>
    public Dictionary<string, string?> HostSettings() =>
        new()
        {
            ["Notifications:Enabled"] = "true",
            ["Notifications:PublishIntervalSeconds"] = "1",
            ["RabbitMq:Host"] = Host,
            ["RabbitMq:Port"] = Port.ToString(),
            ["RabbitMq:User"] = User,
            ["RabbitMq:Password"] = Password,
            ["RabbitMq:Queue"] = $"test-{Guid.NewGuid():N}"
        };
}
