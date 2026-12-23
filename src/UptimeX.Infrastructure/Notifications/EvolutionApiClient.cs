using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace UptimeX.Infrastructure.Notifications;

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
