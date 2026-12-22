using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace UptimeX.Api.Swagger;

/// <summary>
/// Rotas marcadas com [AllowAnonymous] não exigem Bearer (`security: []`) e as que emitem o refresh
/// token documentam o cookie <c>uptimex_rt</c> no cabeçalho Set-Cookie.
/// </summary>
public sealed class AuthOperationFilter : IOperationFilter
{
    private static readonly HashSet<string> CookieRoutes =
        ["api/v1/auth/register", "api/v1/auth/login", "api/v1/auth/refresh"];

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<AllowAnonymousAttribute>().Any())
        {
            operation.Security = [];
        }

        var route = context.ApiDescription.RelativePath?.Trim('/');
        if (route is null || !CookieRoutes.Contains(route) || operation.Responses is null)
        {
            return;
        }

        foreach (var code in new[] { "200", "201" })
        {
            if (operation.Responses.TryGetValue(code, out var success) && success is OpenApiResponse response)
            {
                response.Headers ??= new Dictionary<string, IOpenApiHeader>();
                response.Headers["Set-Cookie"] = new OpenApiHeader
                {
                    Description =
                        "uptimex_rt=<refresh token>; HttpOnly; SameSite=Strict; Path=/api/v1/auth (Secure em HTTPS).",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String }
                };
            }
        }
    }
}
