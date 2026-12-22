namespace UptimeX.Infrastructure.Security;

public sealed record JwtSettings(string Issuer, string Audience, string Key, int AccessTokenMinutes);
