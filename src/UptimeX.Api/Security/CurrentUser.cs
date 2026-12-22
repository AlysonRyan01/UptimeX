using System.Security.Claims;
using UptimeX.Application.Abstractions;

namespace UptimeX.Api.Security;

public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid TenantId =>
        ReadGuid("tenant_id", "org_id", "sub", ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("O principal autenticado não possui um tenant válido.");

    public Guid UserId =>
        ReadGuid("sub", "user_id", ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("O principal autenticado não possui um usuário válido.");

    private Guid? ReadGuid(params string[] claimTypes)
    {
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        foreach (var claimType in claimTypes)
        {
            var value = principal.FindFirst(claimType)?.Value;
            if (Guid.TryParse(value, out var id) && id != Guid.Empty)
            {
                return id;
            }
        }

        return null;
    }
}
