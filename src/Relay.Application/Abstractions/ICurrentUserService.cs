using Relay.Domain.Enums;

namespace Relay.Application.Abstractions;

public interface ICurrentUserService
{
    bool IsAuthenticated { get; }
    Guid? UserId { get; }
    Guid? OrganizationId { get; }
    string? Email { get; }
    string? FullName { get; }
    UserRole? Role { get; }
    string? IpAddress { get; }
    string? UserAgent { get; }
}
