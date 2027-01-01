using Relay.Application.Abstractions;
using Relay.Application.Common.Exceptions;
using Relay.Application.DTOs.Sla;
using Relay.Domain.Entities;
using Relay.Domain.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Relay.Application.Services;

public interface ISlaPolicyService
{
    Task<IReadOnlyList<SlaPolicyDto>> GetPoliciesAsync(CancellationToken cancellationToken = default);
    Task<SlaPolicyDto> UpdateAsync(Guid id, UpdateSlaPolicyRequest request, CancellationToken cancellationToken = default);
}

public sealed class SlaPolicyService : ISlaPolicyService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantProvider _tenantProvider;
    private readonly IDateTimeProvider _clock;
    private readonly ICacheService _cache;
    private readonly IValidator<UpdateSlaPolicyRequest> _validator;

    public SlaPolicyService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantProvider tenantProvider,
        IDateTimeProvider clock,
        ICacheService cache,
        IValidator<UpdateSlaPolicyRequest> validator)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantProvider = tenantProvider;
        _clock = clock;
        _cache = cache;
        _validator = validator;
    }

    public async Task<IReadOnlyList<SlaPolicyDto>> GetPoliciesAsync(CancellationToken cancellationToken = default)
    {
        var policies = await _db.SlaPolicies
            .AsNoTracking()
            .OrderByDescending(p => p.Priority)
            .ToListAsync(cancellationToken);

        return policies
            .Select(p => new SlaPolicyDto(
                p.Id, p.Priority.ToString(), p.Name,
                p.FirstResponseMinutes, p.ResolutionMinutes, p.IsActive, p.UpdatedAtUtc))
            .ToList();
    }

    public async Task<SlaPolicyDto> UpdateAsync(Guid id, UpdateSlaPolicyRequest request, CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.Admin)
            throw new ForbiddenException("Only admins can configure SLA policies.");

        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var policy = await _db.SlaPolicies.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException("SLA policy not found.");

        var oldSummary = $"FR {policy.FirstResponseMinutes}m / Res {policy.ResolutionMinutes}m";
        policy.Name = request.Name.Trim();
        policy.FirstResponseMinutes = request.FirstResponseMinutes;
        policy.ResolutionMinutes = request.ResolutionMinutes;
        policy.IsActive = request.IsActive;
        policy.UpdatedAtUtc = _clock.UtcNow;

        var newSummary = $"FR {policy.FirstResponseMinutes}m / Res {policy.ResolutionMinutes}m";
        var orgId = _tenantProvider.OrganizationId!.Value;

        _db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            ActorUserId = _currentUser.UserId,
            ActorName = _currentUser.FullName ?? "Admin",
            Action = AuditAction.SlaPolicyUpdated,
            EntityType = nameof(SlaPolicy),
            EntityId = policy.Id,
            FieldName = policy.Priority.ToString(),
            OldValue = oldSummary,
            NewValue = newSummary,
            Summary = $"Updated {policy.Priority} SLA policy ({newSummary})",
            CreatedAtUtc = _clock.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.InvalidateDashboardAsync(orgId, cancellationToken);

        return new SlaPolicyDto(
            policy.Id, policy.Priority.ToString(), policy.Name,
            policy.FirstResponseMinutes, policy.ResolutionMinutes, policy.IsActive, policy.UpdatedAtUtc);
    }
}
