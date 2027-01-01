using Relay.Application.Abstractions;
using Relay.Application.Common.Exceptions;
using Relay.Application.Common.Options;
using Relay.Application.DTOs.Auth;
using Relay.Domain.Entities;
using Relay.Domain.Enums;
using Relay.Domain.Rules;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text.RegularExpressions;

namespace Relay.Application.Services;

public interface IAuthService
{
    Task<AuthSessionResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthSessionResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<AuthSessionResult> RefreshAsync(string? rawRefreshToken, CancellationToken cancellationToken = default);
    Task LogoutAsync(string? rawRefreshToken, CancellationToken cancellationToken = default);
    Task<CurrentUserDto> GetCurrentUserAsync(CancellationToken cancellationToken = default);
}

public sealed class AuthService : IAuthService
{
    private readonly IApplicationDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly ICurrentUserService _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly JwtOptions _jwtOptions;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IApplicationDbContext db,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        ICurrentUserService currentUser,
        IDateTimeProvider clock,
        IOptions<JwtOptions> jwtOptions,
        IValidator<LoginRequest> loginValidator,
        IValidator<RegisterRequest> registerValidator,
        ILogger<AuthService> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _currentUser = currentUser;
        _clock = clock;
        _jwtOptions = jwtOptions.Value;
        _loginValidator = loginValidator;
        _registerValidator = registerValidator;
        _logger = logger;
    }

    public async Task<AuthSessionResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(_loginValidator, request, cancellationToken);

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var user = await _db.Users
            .IgnoreQueryFilters()
            .Include(u => u.Organization)
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            _logger.LogWarning("Failed login attempt for {Email}", normalizedEmail);
            throw new UnauthorizedException("Invalid email or password.", "invalid_credentials");
        }

        if (!user.IsActive || !user.Organization.IsActive)
        {
            throw new ForbiddenException("This account or workspace is inactive.", "account_inactive");
        }

        var now = _clock.UtcNow;
        user.LastLoginAtUtc = now;
        user.UpdatedAtUtc = now;

        var session = IssueSession(user, user.Organization, Guid.NewGuid(), now);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("User {UserId} signed into org {OrganizationId}", user.Id, user.OrganizationId);
        return session;
    }

    public async Task<AuthSessionResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(_registerValidator, request, cancellationToken);

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var emailExists = await _db.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (emailExists)
        {
            throw new ConflictException("An account with this email already exists.", "email_already_exists");
        }

        var baseSlug = Slugify(request.OrganizationName);
        var slug = baseSlug;
        var suffix = 1;
        while (await _db.Organizations.AnyAsync(o => o.Slug == slug, cancellationToken))
        {
            suffix++;
            slug = $"{baseSlug}-{suffix}";
        }

        var now = _clock.UtcNow;
        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = request.OrganizationName.Trim(),
            Slug = slug,
            TicketPrefix = BuildPrefix(request.OrganizationName),
            NextTicketSequence = 1001,
            IsActive = true,
            CreatedAtUtc = now
        };

        var user = new User
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            Email = request.Email.Trim().ToLowerInvariant(),
            NormalizedEmail = normalizedEmail,
            FullName = request.FullName.Trim(),
            PasswordHash = _passwordHasher.Hash(request.Password),
            Role = UserRole.Admin,
            JobTitle = string.IsNullOrWhiteSpace(request.JobTitle) ? "Workspace Admin" : request.JobTitle.Trim(),
            IsActive = true,
            LastLoginAtUtc = now,
            CreatedAtUtc = now
        };

        var policies = SlaCalculator.GetDefaultPolicies()
            .Select(p => new SlaPolicy
            {
                Id = Guid.NewGuid(),
                OrganizationId = organization.Id,
                Priority = p.Priority,
                Name = p.Name,
                FirstResponseMinutes = p.FirstResponseMinutes,
                ResolutionMinutes = p.ResolutionMinutes,
                IsActive = true,
                CreatedAtUtc = now
            });

        _db.Organizations.Add(organization);
        _db.Users.Add(user);
        _db.SlaPolicies.AddRange(policies);

        var session = IssueSession(user, organization, Guid.NewGuid(), now);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Created workspace {OrganizationId} ({Slug}) with admin {UserId}", organization.Id, organization.Slug, user.Id);
        return session;
    }

    public async Task<AuthSessionResult> RefreshAsync(string? rawRefreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            throw new UnauthorizedException("Refresh token is missing.", "missing_refresh_token");
        }

        var tokenHash = _jwtTokenService.HashToken(rawRefreshToken);
        var now = _clock.UtcNow;

        var existingToken = await _db.RefreshTokens
            .IgnoreQueryFilters()
            .Include(rt => rt.User)
            .ThenInclude(u => u.Organization)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

        if (existingToken is null)
        {
            throw new UnauthorizedException("Invalid refresh token.", "invalid_refresh_token");
        }

        if (existingToken.IsRevoked)
        {
            // Reuse detection: revoke entire token family to contain token theft.
            var familyTokens = await _db.RefreshTokens
                .IgnoreQueryFilters()
                .Where(rt => rt.TokenFamilyId == existingToken.TokenFamilyId && rt.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);

            foreach (var token in familyTokens)
            {
                token.Revoke(now, "ReuseDetected");
            }

            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogWarning("Refresh token reuse detected for user {UserId}, family {FamilyId}. Revoked {Count} active tokens.",
                existingToken.UserId, existingToken.TokenFamilyId, familyTokens.Count);

            throw new UnauthorizedException("Refresh token has already been used. Please sign in again.", "refresh_token_reused");
        }

        if (existingToken.IsExpired(now))
        {
            existingToken.Revoke(now, "Expired");
            await _db.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedException("Refresh token has expired. Please sign in again.", "refresh_token_expired");
        }

        var user = existingToken.User;
        if (!user.IsActive || !user.Organization.IsActive)
        {
            existingToken.Revoke(now, "AccountInactive");
            await _db.SaveChangesAsync(cancellationToken);
            throw new ForbiddenException("This account or workspace is inactive.", "account_inactive");
        }

        var session = IssueSession(user, user.Organization, existingToken.TokenFamilyId, now);
        var newHash = _jwtTokenService.HashToken(session.RefreshToken);
        existingToken.Revoke(now, "Rotated", newHash);

        await _db.SaveChangesAsync(cancellationToken);
        return session;
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
            return;

        var tokenHash = _jwtTokenService.HashToken(rawRefreshToken);
        var existingToken = await _db.RefreshTokens
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

        if (existingToken is null || existingToken.IsRevoked)
            return;

        existingToken.Revoke(_clock.UtcNow, "Logout");
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CurrentUserDto> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
        {
            throw new UnauthorizedException("Authentication required.");
        }

        var user = await _db.Users
            .Include(u => u.Organization)
            .FirstOrDefaultAsync(u => u.Id == _currentUser.UserId.Value, cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedException("User account no longer exists.");
        }

        return MapUser(user, user.Organization);
    }

    private AuthSessionResult IssueSession(User user, Organization organization, Guid familyId, DateTime now)
    {
        var (accessToken, accessExpiresAtUtc) = _jwtTokenService.GenerateAccessToken(user, organization);
        var rawRefreshToken = _jwtTokenService.GenerateRefreshToken();
        var refreshExpiresAtUtc = now.AddDays(Math.Max(1, _jwtOptions.RefreshTokenDays));

        var refreshTokenEntity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            UserId = user.Id,
            TokenFamilyId = familyId,
            TokenHash = _jwtTokenService.HashToken(rawRefreshToken),
            ExpiresAtUtc = refreshExpiresAtUtc,
            CreatedByIp = _currentUser.IpAddress,
            UserAgent = Truncate(_currentUser.UserAgent, 500),
            CreatedAtUtc = now
        };

        _db.RefreshTokens.Add(refreshTokenEntity);

        var response = new AuthResponse(
            accessToken,
            accessExpiresAtUtc,
            MapUser(user, organization));

        return new AuthSessionResult(response, rawRefreshToken, refreshExpiresAtUtc);
    }

    private static CurrentUserDto MapUser(User user, Organization organization) =>
        new(
            user.Id,
            organization.Id,
            organization.Name,
            organization.Slug,
            user.Email,
            user.FullName,
            user.Role.ToString(),
            user.JobTitle);

    private static async Task ValidateAsync<T>(IValidator<T> validator, T instance, CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(instance, cancellationToken);
        if (!result.IsValid)
        {
            var errors = result.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw new ValidationAppException(errors);
        }
    }

    private static string Slugify(string value)
    {
        var lower = value.Trim().ToLowerInvariant();
        var slug = Regex.Replace(lower, @"[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrWhiteSpace(slug) ? "workspace" : slug[..Math.Min(slug.Length, 60)];
    }

    private static string BuildPrefix(string orgName)
    {
        var letters = new string(orgName.Where(char.IsLetter).Select(char.ToUpperInvariant).Take(3).ToArray());
        return letters.Length >= 2 ? letters : "DF";
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value)) return value;
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
