namespace UptimeX.Api.Contracts.Auth;

public sealed record RegisterRequest(
    string? Name,
    string? Email,
    string? WhatsAppNumber,
    string? Password,
    string? OrganizationName);
