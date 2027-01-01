namespace Relay.Application.DTOs.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record RegisterRequest(
    string OrganizationName,
    string FullName,
    string Email,
    string Password,
    string? JobTitle = null);

public sealed record CurrentUserDto(
    Guid Id,
    Guid OrganizationId,
    string OrganizationName,
    string OrganizationSlug,
    string Email,
    string FullName,
    string Role,
    string? JobTitle);

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    CurrentUserDto User);

public sealed record AuthSessionResult(
    AuthResponse Response,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc);
