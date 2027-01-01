using System.Security.Claims;
using Relay.Application.Abstractions;
using Relay.Domain.Enums;
using Microsoft.AspNetCore.Http;

namespace Relay.Infrastructure.Identity;

public static class RelayClaimTypes
{
    public const string OrganizationId = "org_id";
    public const string OrganizationSlug = "org_slug";
    public const string OrganizationName = "org_name";
}

public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public Guid? UserId
    {
        get
        {
            var raw = User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? User?.FindFirstValue("sub");
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public Guid? OrganizationId
    {
        get
        {
            var raw = User?.FindFirstValue(RelayClaimTypes.OrganizationId);
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public string? Email => User?.FindFirstValue(ClaimTypes.Email) ?? User?.FindFirstValue("email");

    public string? FullName => User?.FindFirstValue(ClaimTypes.Name) ?? User?.FindFirstValue("name");

    public UserRole? Role
    {
        get
        {
            var raw = User?.FindFirstValue(ClaimTypes.Role) ?? User?.FindFirstValue("role");
            return Enum.TryParse<UserRole>(raw, ignoreCase: true, out var role) ? role : null;
        }
    }

    public string? IpAddress => _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent => _httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString();
}

public sealed class TenantProvider : ITenantProvider
{
    private readonly ICurrentUserService _currentUser;

    public TenantProvider(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    public Guid? OrganizationId => _currentUser.OrganizationId;
}
