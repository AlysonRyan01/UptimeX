using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace UptimeX.Api.Swagger;

public sealed class LocationHeaderOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (operation.Responses is null
            || !operation.Responses.TryGetValue("201", out var createdResponse)
            || createdResponse is not OpenApiResponse response)
        {
            return;
        }

        response.Headers ??= new Dictionary<string, IOpenApiHeader>();
        response.Headers["Location"] = new OpenApiHeader
        {
            Description = "URL do recurso criado.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String }
        };
    }
}
