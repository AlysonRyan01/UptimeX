namespace UptimeX.Api.Security;

public static class RefreshTokenCookie
{
    public const string Name = "uptimex_rt";
    public const string Path = "/api/v1/auth";

    public static string? Read(HttpRequest request) =>
        request.Cookies.TryGetValue(Name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    public static void Write(HttpResponse response, string token, DateTimeOffset expiresAtUtc) =>
        response.Cookies.Append(Name, token, CreateOptions(response.HttpContext.Request, expiresAtUtc));

    public static void Clear(HttpResponse response) =>
        response.Cookies.Append(
            Name,
            string.Empty,
            CreateOptions(response.HttpContext.Request, DateTimeOffset.UnixEpoch));

    private static CookieOptions CreateOptions(HttpRequest request, DateTimeOffset expiresAtUtc) => new()
    {
        HttpOnly = true,
        Secure = request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expiresAtUtc,
        IsEssential = true
    };
}
