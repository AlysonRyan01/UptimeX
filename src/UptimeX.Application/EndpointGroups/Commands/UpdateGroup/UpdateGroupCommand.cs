namespace UptimeX.Application.EndpointGroups.Commands.UpdateGroup;

public sealed record UpdateGroupCommand(Guid Id, string? Name, string? Description);
