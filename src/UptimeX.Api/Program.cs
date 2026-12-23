using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Events;
using UptimeX.Api.Extensions;
using UptimeX.Api.Middleware;
using UptimeX.Api.Security;
using UptimeX.Application;
using UptimeX.Infrastructure;
using UptimeX.Infrastructure.Realtime;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((_, services, configuration) => configuration
    .MinimumLevel.Information()
    // Os logs de requisição do ASP.NET trazem a query string, e o hub recebe o access token por ela.
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(
                entry => ToCamelCase(entry.Key),
                entry => entry.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "Valor inválido."
                        : error.ErrorMessage)
                    .ToArray());

        var problem = new ProblemDetails
        {
            Type = "https://httpstatuses.com/400",
            Title = "Dados inválidos",
            Status = StatusCodes.Status400BadRequest,
            Detail = "Dados inválidos.",
            Instance = context.HttpContext.Request.Path
        };
        problem.Extensions["errors"] = errors;

        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = { "application/problem+json" }
        };
    };
});

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "UptimeX API",
        Version = "v1"
    });
    options.AddSecurityDefinition("bearerAuth", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Name = "Authorization",
        Description = "Autenticação JWT Bearer"
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("bearerAuth", document)] = []
    });
    options.OperationFilter<UptimeX.Api.Swagger.LocationHeaderOperationFilter>();
    options.OperationFilter<UptimeX.Api.Swagger.AuthOperationFilter>();
});

builder.Services.AddApplication();
builder.Services.Configure<UptimeX.Application.Auth.AuthOptions>(options =>
{
    builder.Configuration.GetSection(UptimeX.Application.Auth.AuthOptions.SectionName).Bind(options);
    options.FrontendBaseUrl = builder.Configuration["Frontend:BaseUrl"] ?? options.FrontendBaseUrl;
});
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' não configurada.");
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddAuthInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddMonitoring(builder.Configuration, builder.Environment);
builder.Services.AddNotifications(builder.Configuration, builder.Environment);
builder.Services.AddUptimeXRateLimiting(builder.Configuration);
builder.Services.AddRealtime(builder.Configuration);
if (builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });
}
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddUptimeXAuthentication(builder.Configuration, builder.Environment);

var app = builder.Build();

// Opcional (desligado por padrão): aplica as migrations ao iniciar, usado pelo docker-compose.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<UptimeX.Infrastructure.Persistence.AppDbContext>().Database.Migrate();
}

if (app.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
{
    app.UseForwardedHeaders();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.MapHub<DashboardHub>(DashboardHub.Path, options => options.CloseOnAuthenticationExpiration = true);

app.Run();

static string ToCamelCase(string key)
{
    if (string.IsNullOrEmpty(key))
    {
        return key;
    }

    return JsonNamingPolicy.CamelCase.ConvertName(key);
}

public partial class Program;
