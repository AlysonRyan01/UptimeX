namespace UptimeX.Application.Auth.Dtos;

public sealed record OrganizationSummaryDto(Guid Id, string Name);

public sealed record UserDto(
    Guid Id,
    string Name,
    string Email,
    string WhatsAppNumber,
    OrganizationSummaryDto Organization);
