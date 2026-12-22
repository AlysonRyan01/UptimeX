namespace UptimeX.Application.Auth.Commands.Register;

public sealed record RegisterCommand(
    string? Name,
    string? Email,
    string? WhatsAppNumber,
    string? Password,
    string? OrganizationName);
