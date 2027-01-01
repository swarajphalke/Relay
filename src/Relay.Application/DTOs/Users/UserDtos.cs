using Relay.Domain.Enums;

namespace Relay.Application.DTOs.Users;

public sealed record TeamMemberDto(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    string? JobTitle,
    bool IsActive,
    int OpenAssignedTickets,
    DateTime? LastLoginAtUtc,
    DateTime CreatedAtUtc);

public sealed record InviteUserRequest(
    string FullName,
    string Email,
    UserRole Role,
    string? JobTitle,
    string TemporaryPassword);

public sealed record UpdateUserRequest(
    UserRole? Role = null,
    bool? IsActive = null,
    string? JobTitle = null);
