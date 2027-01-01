using Relay.Domain.Entities;

namespace Relay.Application.Abstractions;

public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(User user, Organization organization);
    string GenerateRefreshToken();
    string HashToken(string rawToken);
}
