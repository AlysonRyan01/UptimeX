using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UptimeX.Infrastructure.Notifications;

namespace UptimeX.Api.IntegrationTests.Notifications;

public sealed class PasswordResetNotificationTests
{
    private const string Number = "5511912345678";
    private const string Link = "http://frontend.test/redefinir-senha#token=segredo-do-token";
    private const string ApiKey = "chave-super-secreta";

    private sealed class StubHandler(Func<HttpRequestMessage, HttpStatusCode> respond) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls.Add((request, request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken)));
            return new HttpResponseMessage(respond(request));
        }
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception) + (exception is null ? string.Empty : exception.ToString()));
    }

    private static IOptions<EvolutionOptions> Options() => Microsoft.Extensions.Options.Options.Create(new EvolutionOptions
    {
        Enabled = true,
        BaseUrl = "http://evolution.test/",
        ApiKey = ApiKey,
        Instance = "uptimex",
        RetryBaseDelayMilliseconds = 1
    });

    private static (PasswordResetDeliveryService Service, PasswordResetNotifier Notifier, CapturingLogger<PasswordResetDeliveryService> Logs)
        Create(StubHandler handler)
    {
        var options = Options();
        var client = new EvolutionApiClient(
            new HttpClient(handler) { BaseAddress = new Uri("http://evolution.test/") },
            options);
        var queue = new PasswordResetQueue();
        var logs = new CapturingLogger<PasswordResetDeliveryService>();
        return (
            new PasswordResetDeliveryService(queue, client, options, logs),
            new PasswordResetNotifier(queue, new CapturingLogger<PasswordResetNotifier>()),
            logs);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task Delivery_SendsNumberAndTextWithApiKeyHeader()
    {
        var handler = new StubHandler(_ => HttpStatusCode.Created);
        var (service, notifier, _) = Create(handler);
        await service.StartAsync(CancellationToken.None);

        notifier.Enqueue(Number, Link);
        await WaitForAsync(() => handler.Calls.Count == 1);
        await service.StopAsync(CancellationToken.None);

        var (request, body) = Assert.Single(handler.Calls);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/message/sendText/uptimex", request.RequestUri!.AbsolutePath);
        Assert.Equal(ApiKey, Assert.Single(request.Headers.GetValues("apikey")));
        using var json = JsonDocument.Parse(body);
        Assert.Equal(Number, json.RootElement.GetProperty("number").GetString());
        Assert.Contains(Link, json.RootElement.GetProperty("text").GetString());
    }

    [Fact]
    public async Task Delivery_RetriesUpToThreeTimesAndThenGivesUpWithoutThrowing()
    {
        var handler = new StubHandler(_ => HttpStatusCode.InternalServerError);
        var (service, notifier, logs) = Create(handler);
        await service.StartAsync(CancellationToken.None);

        notifier.Enqueue(Number, Link);
        await WaitForAsync(() => logs.Messages.Any(message => message.Contains("não entregue")));
        await service.StopAsync(CancellationToken.None);

        Assert.Equal(3, handler.Calls.Count);
    }

    [Fact]
    public async Task Delivery_RecoversWhenALaterAttemptSucceeds()
    {
        var attempts = 0;
        var handler = new StubHandler(_ => ++attempts < 3 ? HttpStatusCode.BadGateway : HttpStatusCode.Created);
        var (service, notifier, logs) = Create(handler);
        await service.StartAsync(CancellationToken.None);

        notifier.Enqueue(Number, Link);
        await WaitForAsync(() => handler.Calls.Count == 3);
        await service.StopAsync(CancellationToken.None);

        Assert.Equal(3, handler.Calls.Count);
        Assert.DoesNotContain(logs.Messages, message => message.Contains("não entregue"));
    }

    [Fact]
    public async Task Enqueue_ReturnsImmediatelyEvenWhenTheProviderIsDown()
    {
        var handler = new StubHandler(_ => HttpStatusCode.ServiceUnavailable);
        var (_, notifier, _) = Create(handler);

        var exception = Record.Exception(() => notifier.Enqueue(Number, Link));

        Assert.Null(exception);
        Assert.Empty(handler.Calls);
    }

    [Fact]
    public async Task Logs_NeverContainTextNumberLinkOrApiKey()
    {
        var handler = new StubHandler(_ => HttpStatusCode.InternalServerError);
        var (service, notifier, logs) = Create(handler);
        await service.StartAsync(CancellationToken.None);

        notifier.Enqueue(Number, Link);
        await WaitForAsync(() => logs.Messages.Any(message => message.Contains("não entregue")));
        await service.StopAsync(CancellationToken.None);

        Assert.NotEmpty(logs.Messages);
        foreach (var message in logs.Messages)
        {
            Assert.DoesNotContain(Number, message);
            Assert.DoesNotContain("segredo-do-token", message);
            Assert.DoesNotContain("redefinir-senha", message);
            Assert.DoesNotContain(ApiKey, message);
        }
    }
}
