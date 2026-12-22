namespace UptimeX.Application.Auth.Dtos;

/// <summary>Resposta pública de autenticação (sem o refresh token, que vai em cookie).</summary>
public sealed record AuthResultDto(string AccessToken, int ExpiresInSeconds, UserDto User);

/// <summary>Resultado interno: inclui o refresh token em texto para o controller gravar o cookie.</summary>
public sealed record AuthSession(AuthResultDto Result, string RefreshToken, DateTimeOffset RefreshExpiresAtUtc);
