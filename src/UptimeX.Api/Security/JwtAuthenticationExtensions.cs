using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using UptimeX.Application.Abstractions;
using UptimeX.Domain.Repositories;

namespace UptimeX.Api.Security;

public static class JwtAuthenticationExtensions
{
    public static IServiceCollection AddUptimeXAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var devAuthEnabled = configuration.GetValue<bool>("DevAuth:Enabled");
        if (devAuthEnabled && !environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "DevAuth não pode ser habilitado fora do ambiente Development.");
        }

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        // Toda rota exige autenticação, salvo as marcadas explicitamente com [AllowAnonymous].
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        if (devAuthEnabled)
        {
            services
                .AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = DevelopmentAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = DevelopmentAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, DevelopmentAuthenticationHandler>(
                    DevelopmentAuthenticationHandler.SchemeName,
                    _ => { });

            return services;
        }

        var issuer = configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException("Jwt:Issuer não configurado.");
        var audience = configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException("Jwt:Audience não configurado.");
        var key = configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
        {
            throw new InvalidOperationException(
                "Jwt:Key deve ser configurada com pelo menos 32 caracteres.");
        }

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                options.Events = new JwtBearerEvents
                {
                    // WebSocket não envia Authorization: o token vem na query, aceito somente nos hubs.
                    OnMessageReceived = context =>
                    {
                        if (context.HttpContext.Request.Path.StartsWithSegments("/hubs")
                            && context.Request.Query["access_token"] is { Count: > 0 } token)
                        {
                            context.Token = token;
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = ValidateSessionAsync,
                    OnChallenge = WriteUnauthorizedProblemAsync
                };
            });

        return services;
    }

    // O access token só vale enquanto a sessão estiver ativa e o usuário ativo (logout, reuso de
    // refresh token e redefinição de senha têm efeito imediato).
    private static async Task ValidateSessionAsync(TokenValidatedContext context)
    {
        var principal = context.Principal;
        var userId = ReadGuid(principal, "sub");
        var tenantId = ReadGuid(principal, "tenant_id");
        var sessionId = ReadGuid(principal, "sid");

        if (userId is null || tenantId is null || sessionId is null)
        {
            context.Fail("Token sem os claims obrigatórios.");
            return;
        }

        var sessions = context.HttpContext.RequestServices.GetRequiredService<ISessionRepository>();
        var now = context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        var active = await sessions.IsActiveAsync(
            sessionId.Value,
            userId.Value,
            now,
            context.HttpContext.RequestAborted);

        if (!active)
        {
            context.Fail("Sessão encerrada.");
        }
    }

    private static Task WriteUnauthorizedProblemAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse();

        var problem = new ProblemDetails
        {
            Type = "https://httpstatuses.com/401",
            Title = "Não autenticado",
            Status = StatusCodes.Status401Unauthorized,
            Detail = "Autenticação necessária ou sessão expirada.",
            Instance = context.Request.Path
        };

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Bearer";
        return context.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json");
    }

    private static Guid? ReadGuid(System.Security.Claims.ClaimsPrincipal? principal, string claimType) =>
        Guid.TryParse(principal?.FindFirst(claimType)?.Value, out var id) && id != Guid.Empty ? id : null;
}
