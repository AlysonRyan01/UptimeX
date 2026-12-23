namespace UptimeX.Application.Auth.Dtos;

public sealed record AuthResultDto(string AccessToken, int ExpiresInSeconds, UserDto User);

public sealed record AuthSession(AuthResultDto Result, string RefreshToken, DateTimeOffset RefreshExpiresAtUtc);
