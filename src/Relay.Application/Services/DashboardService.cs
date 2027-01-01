using Relay.Application.Abstractions;
using Relay.Application.Common.Exceptions;
using Relay.Application.DTOs.Dashboard;
using Relay.Domain.Enums;
using Relay.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace Relay.Application.Services;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EmailOutboxItemDto>> GetEmailOutboxAsync(int limit = 50, CancellationToken cancellationToken = default);
}

public sealed class DashboardService : IDashboardService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantProvider _tenantProvider;
    private readonly ICacheService _cache;
    private readonly IDateTimeProvider _clock;

    public DashboardService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantProvider tenantProvider,
        ICacheService cache,
        IDateTimeProvider clock)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantProvider = tenantProvider;
        _cache = cache;
        _clock = clock;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role is not (UserRole.Admin or UserRole.Agent) || !_tenantProvider.HasTenant)
            throw new ForbiddenException("Dashboard analytics are available to agents and admins.");

        var orgId = _tenantProvider.OrganizationId!.Value;
        var cacheKey = CacheKeys.DashboardSummary(orgId);

        var cached = await _cache.GetAsync<DashboardSummaryDto>(cacheKey, cancellationToken);
        if (cached is not null)
            return cached;

        var now = _clock.UtcNow;
        var sevenDaysAgo = now.AddDays(-7);
        var fourteenDaysAgo = now.Date.AddDays(-13);

        var tickets = await _db.Tickets
            .AsNoTracking()
            .Include(t => t.Requester)
            .Include(t => t.Assignee)
            .ToListAsync(cancellationToken);

        var openList = tickets.Where(t => t.Status is not (TicketStatus.Resolved or TicketStatus.Closed)).ToList();
        var openTickets = openList.Count;
        var unassignedTickets = openList.Count(t => t.AssigneeId is null);
        var atRiskTickets = openList.Count(t => SlaCalculator.EvaluateState(t, now) == SlaHealthState.AtRisk);
        var breachedTickets = openList.Count(t => SlaCalculator.EvaluateState(t, now) == SlaHealthState.Breached);
        var resolvedLast7Days = tickets.Count(t => t.ResolvedAtUtc.HasValue && t.ResolvedAtUtc.Value >= sevenDaysAgo);

        var totalForSla = tickets.Count;
        var nonBreached = tickets.Count(t => !t.IsSlaBreached && SlaCalculator.EvaluateState(t, now) != SlaHealthState.Breached);
        var slaCompliance = totalForSla == 0 ? 100.0 : Math.Round((nonBreached * 100.0) / totalForSla, 1);

        var respondedTickets = tickets.Where(t => t.FirstRespondedAtUtc.HasValue).ToList();
        var avgFirstResponseMin = respondedTickets.Count == 0
            ? 0
            : Math.Round(respondedTickets.Average(t => Math.Max(0, (t.FirstRespondedAtUtc!.Value - t.CreatedAtUtc).TotalMinutes)), 1);

        var resolvedTickets = tickets.Where(t => t.ResolvedAtUtc.HasValue).ToList();
        var avgResolutionHours = resolvedTickets.Count == 0
            ? 0
            : Math.Round(resolvedTickets.Average(t => Math.Max(0, (t.ResolvedAtUtc!.Value - t.CreatedAtUtc).TotalHours)), 1);

        var volumeTrend = Enumerable.Range(0, 14)
            .Select(offset => fourteenDaysAgo.AddDays(offset))
            .Select(day =>
            {
                var nextDay = day.AddDays(1);
                return new VolumePointDto(
                    day.ToString("yyyy-MM-dd"),
                    day.ToString("MMM d"),
                    tickets.Count(t => t.CreatedAtUtc >= day && t.CreatedAtUtc < nextDay),
                    tickets.Count(t => t.ResolvedAtUtc.HasValue && t.ResolvedAtUtc.Value >= day && t.ResolvedAtUtc.Value < nextDay));
            })
            .ToList();

        var byStatus = Enum.GetValues<TicketStatus>()
            .Select(s => new BreakdownItemDto(s.ToString(), tickets.Count(t => t.Status == s)))
            .ToList();

        var byPriority = Enum.GetValues<TicketPriority>()
            .Select(p => new BreakdownItemDto(p.ToString(), openList.Count(t => t.Priority == p)))
            .ToList();

        var staff = await _db.Users
            .AsNoTracking()
            .Where(u => u.IsActive && u.Role != UserRole.Customer)
            .OrderByDescending(u => u.Role)
            .ThenBy(u => u.FullName)
            .ToListAsync(cancellationToken);

        var agentWorkload = staff.Select(u => new AgentWorkloadDto(
            u.Id,
            u.FullName,
            u.Role.ToString(),
            openList.Count(t => t.AssigneeId == u.Id),
            tickets.Count(t => t.AssigneeId == u.Id && t.ResolvedAtUtc.HasValue && t.ResolvedAtUtc.Value >= fourteenDaysAgo),
            openList.Count(t => t.AssigneeId == u.Id && SlaCalculator.EvaluateState(t, now) == SlaHealthState.Breached)))
            .ToList();

        var ticketIds = openList.Select(t => t.Id).ToList();
        var commentCounts = await _db.TicketComments
            .AsNoTracking()
            .Where(c => ticketIds.Contains(c.TicketId))
            .GroupBy(c => c.TicketId)
            .Select(g => new { TicketId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TicketId, x => x.Count, cancellationToken);

        var attachmentCounts = await _db.TicketAttachments
            .AsNoTracking()
            .Where(a => ticketIds.Contains(a.TicketId))
            .GroupBy(a => a.TicketId)
            .Select(g => new { TicketId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TicketId, x => x.Count, cancellationToken);

        var needsAttention = openList
            .Where(t => SlaCalculator.EvaluateState(t, now) is SlaHealthState.Breached or SlaHealthState.AtRisk)
            .OrderBy(t => SlaCalculator.EvaluateState(t, now) == SlaHealthState.Breached ? 0 : 1)
            .ThenBy(t => t.FirstRespondedAtUtc == null ? t.FirstResponseDueUtc : t.ResolutionDueUtc)
            .Take(8)
            .Select(t => TicketService.MapListItem(
                t,
                commentCounts.GetValueOrDefault(t.Id, 0),
                attachmentCounts.GetValueOrDefault(t.Id, 0),
                now))
            .ToList();

        var summary = new DashboardSummaryDto(
            openTickets,
            unassignedTickets,
            atRiskTickets,
            breachedTickets,
            resolvedLast7Days,
            slaCompliance,
            avgFirstResponseMin,
            avgResolutionHours,
            volumeTrend,
            byStatus,
            byPriority,
            agentWorkload,
            needsAttention,
            now);

        await _cache.SetAsync(cacheKey, summary, TimeSpan.FromSeconds(60), cancellationToken);
        return summary;
    }

    public async Task<IReadOnlyList<EmailOutboxItemDto>> GetEmailOutboxAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        if (_currentUser.Role != UserRole.Admin)
            throw new ForbiddenException("Only admins can view the email outbox.");

        var rows = await _db.EmailOutboxMessages
            .AsNoTracking()
            .OrderByDescending(e => e.CreatedAtUtc)
            .Take(Math.Clamp(limit, 1, 100))
            .ToListAsync(cancellationToken);

        return rows.Select(e => new EmailOutboxItemDto(
            e.Id, e.ToEmail, e.Subject, e.Body, e.Status.ToString(),
            e.AttemptCount, e.SentAtUtc, e.LastError, e.CorrelationType, e.CreatedAtUtc)).ToList();
    }
}
