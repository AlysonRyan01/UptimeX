using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace UptimeX.Api.Extensions;

public static class RateLimitingExtensions
{
    public const string CredentialsPolicy = "auth-credentials";
    public const string RecoveryPolicy = "auth-recovery";
    public const string ManualCheckPolicy = "manual-check";

    public static IServiceCollection AddUptimeXRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var credentialsLimit = configuration.GetValue("RateLimiting:CredentialsPermitLimit", 10);
        var credentialsWindow = TimeSpan.FromSeconds(
            configuration.GetValue("RateLimiting:CredentialsWindowSeconds", 60));
        var recoveryLimit = configuration.GetValue("RateLimiting:RecoveryPermitLimit", 5);
        var recoveryWindow = TimeSpan.FromSeconds(
            configuration.GetValue("RateLimiting:RecoveryWindowSeconds", 900));

        var manualLimit = configuration.GetValue("Monitoring:ManualChecksPerMinute", 10);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(CredentialsPolicy, context =>
                Partition(context, credentialsLimit, credentialsWindow, CredentialsPolicy));
            options.AddPolicy(RecoveryPolicy, context =>
                Partition(context, recoveryLimit, recoveryWindow, RecoveryPolicy));
            options.AddPolicy(ManualCheckPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    $"{ManualCheckPolicy}:{UserKey(context)}",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = manualLimit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));

            options.OnRejected = async (context, cancellationToken) =>
            {
                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;

                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
                }

                var problem = new ProblemDetails
                {
                    Type = "https://httpstatuses.com/429",
                    Title = "Muitas requisições",
                    Status = StatusCodes.Status429TooManyRequests,
                    Detail = "Muitas tentativas em pouco tempo. Aguarde um instante e tente novamente.",
                    Instance = context.HttpContext.Request.Path
                };
                problem.Extensions["code"] = "rate_limited";

                await response.WriteAsJsonAsync(
                    problem,
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken: cancellationToken);
            };
        });

        return services;
    }

    private static string UserKey(HttpContext context) =>
        context.User.FindFirst("sub")?.Value
        ?? context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
        ?? context.Connection.RemoteIpAddress?.ToString()
        ?? "unknown";

    private static RateLimitPartition<string> Partition(
        HttpContext context,
        int permitLimit,
        TimeSpan window,
        string policy) =>
        RateLimitPartition.GetFixedWindowLimiter(
            $"{policy}:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = window,
                QueueLimit = 0,
                AutoReplenishment = true
            });
}
