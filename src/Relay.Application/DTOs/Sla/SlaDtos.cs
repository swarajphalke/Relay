namespace Relay.Application.DTOs.Sla;

public sealed record SlaPolicyDto(
    Guid Id,
    string Priority,
    string Name,
    int FirstResponseMinutes,
    int ResolutionMinutes,
    bool IsActive,
    DateTime? UpdatedAtUtc);

public sealed record UpdateSlaPolicyRequest(
    string Name,
    int FirstResponseMinutes,
    int ResolutionMinutes,
    bool IsActive);
