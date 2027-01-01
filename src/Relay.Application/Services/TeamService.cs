using Relay.Application.Abstractions;
using Relay.Application.Common.Exceptions;
using Relay.Application.DTOs.Users;
using Relay.Domain.Entities;
using Relay.Domain.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Relay.Application.Services;

public interface ITeamService
{
    Task<IReadOnlyList<TeamMemberDto>> GetMembersAsync(bool agentsOnly = false, CancellationToken cancellationToken = default);
    Task<TeamMemberDto> InviteAsync(InviteUserRequest request, CancellationToken cancellationToken = default);
    Task<TeamMemberDto> UpdateAsync(Guid userId, UpdateUserRequest request, CancellationToken cancellationToken = default);
}

public sealed class TeamService : ITeamService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantProvider _tenantProvider;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IEmailService _emailService;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<InviteUserRequest> _inviteValidator;

    public TeamService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantProvider tenantProvider,
        IPasswordHasher passwordHasher,
        IEmailService emailService,
        IDateTimeProvider clock,
        IValidator<InviteUserRequest> inviteValidator)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantProvider = tenantProvider;
        _passwordHasher = passwordHasher;
        _emailService = emailService;
        _clock = clock;
        _inviteValidator = inviteValidator;
    }

    public async Task<IReadOnlyList<TeamMemberDto>> GetMembersAsync(bool agentsOnly = false, CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role == UserRole.Customer && !agentsOnly)
            throw new ForbiddenException("Only agents and admins can view the full team directory.");

        var query = _db.Users.AsNoTracking();
        if (agentsOnly)
            query = query.Where(u => u.IsActive && u.Role != UserRole.Customer);

        var openCounts = await _db.Tickets
            .AsNoTracking()
            .Where(t => t.AssigneeId != null && t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed)
            .GroupBy(t => t.AssigneeId!.Value)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, cancellationToken);

        var users = await query
            .OrderByDescending(u => u.Role)
            .ThenBy(u => u.FullName)
            .ToListAsync(cancellationToken);

        return users.Select(u => new TeamMemberDto(
            u.Id,
            u.Email,
            u.FullName,
            u.Role.ToString(),
            u.JobTitle,
            u.IsActive,
            openCounts.GetValueOrDefault(u.Id, 0),
            u.LastLoginAtUtc,
            u.CreatedAtUtc)).ToList();
    }

    public async Task<TeamMemberDto> InviteAsync(InviteUserRequest request, CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.Admin)
            throw new ForbiddenException("Only admins can invite team members.");

        var validation = await _inviteValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var exists = await _db.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (exists)
            throw new ConflictException("A user with this email already exists.", "email_already_exists");

        var orgId = _tenantProvider.OrganizationId!.Value;
        var org = await _db.Organizations.FirstAsync(o => o.Id == orgId, cancellationToken);
        var now = _clock.UtcNow;

        var user = new User
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            Email = request.Email.Trim().ToLowerInvariant(),
            NormalizedEmail = normalizedEmail,
            FullName = request.FullName.Trim(),
            PasswordHash = _passwordHasher.Hash(request.TemporaryPassword),
            Role = request.Role,
            JobTitle = string.IsNullOrWhiteSpace(request.JobTitle) ? null : request.JobTitle.Trim(),
            IsActive = true,
            CreatedAtUtc = now
        };

        _db.Users.Add(user);
        _db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            ActorUserId = _currentUser.UserId,
            ActorName = _currentUser.FullName ?? "Admin",
            Action = AuditAction.UserInvited,
            EntityType = nameof(User),
            EntityId = user.Id,
            NewValue = $"{user.Email} ({user.Role})",
            Summary = $"Invited {user.FullName} as {user.Role}",
            CreatedAtUtc = now
        });

        await _db.SaveChangesAsync(cancellationToken);

        await _emailService.QueueAsync(
            orgId,
            user.Email,
            $"You're invited to {org.Name} on Relay",
            $"Hello {user.FullName}, you have been added to {org.Name} as a {user.Role}. Sign in with your email and the temporary password provided by your administrator.",
            "UserInvite",
            user.Id,
            cancellationToken);

        return new TeamMemberDto(
            user.Id, user.Email, user.FullName, user.Role.ToString(),
            user.JobTitle, user.IsActive, 0, null, user.CreatedAtUtc);
    }

    public async Task<TeamMemberDto> UpdateAsync(Guid userId, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.Admin)
            throw new ForbiddenException("Only admins can manage user roles or status.");

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        if (user.Id == _currentUser.UserId && request.IsActive == false)
            throw new ConflictException("You cannot deactivate your own admin account.");

        if (request.Role.HasValue)
            user.Role = request.Role.Value;

        if (request.IsActive.HasValue)
            user.IsActive = request.IsActive.Value;

        if (request.JobTitle is not null)
            user.JobTitle = string.IsNullOrWhiteSpace(request.JobTitle) ? null : request.JobTitle.Trim();

        user.UpdatedAtUtc = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        var openCount = await _db.Tickets
            .CountAsync(t => t.AssigneeId == user.Id && t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed, cancellationToken);

        return new TeamMemberDto(
            user.Id, user.Email, user.FullName, user.Role.ToString(),
            user.JobTitle, user.IsActive, openCount, user.LastLoginAtUtc, user.CreatedAtUtc);
    }
}
