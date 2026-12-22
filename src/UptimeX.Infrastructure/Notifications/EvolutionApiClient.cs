using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace UptimeX.Infrastructure.Notifications;

/// <summary>
/// Cliente da Evolution API (WhatsApp). Rota e corpo seguem a série v2 da Evolution API
/// (POST message/sendText/{instance}, cabeçalho apikey) e MUST ser confirmados contra a
/// documentação oficial da versão fixada no docker-compose.
/// </summary>
public sealed class EvolutionApiClient(HttpClient httpClient, IOptions<EvolutionOptions> options)
{
    public async Task SendTextAsync(string number, string text, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"message/sendText/{Uri.EscapeDataString(settings.Instance)}")
        {
            Content = JsonContent.Create(new { number, text })
        };
        request.Headers.Add("apikey", settings.ApiKey);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
