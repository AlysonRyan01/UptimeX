using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace UptimeX.Api.Security;

public sealed class DevelopmentAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "DevAuth";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var tenantHeader = Request.Headers["X-Dev-Tenant-Id"].FirstOrDefault();
        var userHeader = Request.Headers["X-Dev-User-Id"].FirstOrDefault();

        if (!Guid.TryParse(tenantHeader, out var tenantId)
            || !Guid.TryParse(userHeader, out var userId)
            || tenantId == Guid.Empty
            || userId == Guid.Empty)
        {
            return Task.FromResult(
                AuthenticateResult.Fail("Headers X-Dev-Tenant-Id e X-Dev-User-Id ausentes ou inválidos."));
        }

        var claims = new[]
        {
            new Claim("tenant_id", tenantId.ToString()),
            new Claim("sub", userId.ToString()),
            new Claim("user_id", userId.ToString())
        };

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
