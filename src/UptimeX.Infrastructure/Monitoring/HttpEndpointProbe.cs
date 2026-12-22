using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using UptimeX.Application.Abstractions;
using UptimeX.Application.Monitoring;
using UptimeX.Domain.Enums;

namespace UptimeX.Infrastructure.Monitoring;

public sealed class BlockedDestinationException : Exception
{
    public BlockedDestinationException()
        : base("destino não permitido")
    {
    }
}

/// <summary>
/// Executa a requisição de verificação sem seguir redirecionamentos, sem proxy e sem ler o corpo.
/// A proteção contra destinos internos é aplicada no endereço realmente conectado.
/// </summary>
public sealed class HttpEndpointProbe : IEndpointProbe, IDisposable
{
    private readonly HttpClient _client;
    private readonly MonitoringOptions _options;

    public HttpEndpointProbe(MonitoringOptions options)
    {
        _options = options;
        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            UseCookies = false,
            MaxResponseHeadersLength = options.MaxResponseHeadersKilobytes,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectCallback = ConnectAsync,
            SslOptions = new SslClientAuthenticationOptions()
        };

        _client = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    public async Task<ProbeOutcome> ProbeAsync(
        string url,
        EndpointHttpMethod method,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            using var request = new HttpRequestMessage(new HttpMethod(method.ToString()), url);
            request.Headers.UserAgent.ParseAdd(_options.UserAgent);
            if (method is EndpointHttpMethod.POST or EndpointHttpMethod.PUT or EndpointHttpMethod.PATCH)
            {
                request.Content = new ByteArrayContent([]);
                request.Content.Headers.ContentLength = 0;
            }

            using var response = await _client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutSource.Token);

            var elapsed = (int)stopwatch.ElapsedMilliseconds;
            return new ProbeOutcome((int)response.StatusCode, elapsed, elapsed, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return Failed(stopwatch, CheckFailureCategory.Timeout);
        }
        catch (Exception exception)
        {
            return Failed(stopwatch, Classify(exception));
        }
    }

    public void Dispose() => _client.Dispose();

    private static ProbeOutcome Failed(Stopwatch stopwatch, CheckFailureCategory category) =>
        new(null, null, (int)stopwatch.ElapsedMilliseconds, category);

    private static CheckFailureCategory Classify(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException!)
        {
            switch (current)
            {
                case BlockedDestinationException:
                    return CheckFailureCategory.BlockedDestination;
                case AuthenticationException:
                    return CheckFailureCategory.TlsFailure;
                case SocketException socket when socket.SocketErrorCode is
                    SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain:
                    return CheckFailureCategory.DnsFailure;
                case HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError }:
                    return CheckFailureCategory.DnsFailure;
                case HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError }:
                    return CheckFailureCategory.TlsFailure;
            }

            if (current.InnerException is null)
            {
                break;
            }
        }

        return CheckFailureCategory.ConnectionFailed;
    }

    private async ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host.Trim('[', ']');
        var addresses = IPAddress.TryParse(host, out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(host, cancellationToken);

        if (addresses.Length == 0)
        {
            throw new SocketException((int)SocketError.HostNotFound);
        }

        if (!_options.AllowPrivateDestinations && addresses.Any(DestinationGuard.IsBlocked))
        {
            throw new BlockedDestinationException();
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
