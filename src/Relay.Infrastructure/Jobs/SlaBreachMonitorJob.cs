using Relay.Application.Abstractions;
using Relay.Domain.Entities;
using Relay.Domain.Enums;
using Relay.Domain.Rules;
using Relay.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Relay.Infrastructure.Jobs;

public sealed class SlaBreachMonitorJob
{
    public const string RecurringJobId = "relay-sla-breach-monitor";

    private readonly RelayDbContext _db;
    private readonly IDateTimeProvider _clock;
    private readonly IEmailService _emailService;
    private readonly ICacheService _cache;
    private readonly ITicketRealtimeNotifier _realtime;
    private readonly ILogger<SlaBreachMonitorJob> _logger;

    public SlaBreachMonitorJob(
        RelayDbContext db,
        IDateTimeProvider clock,
        IEmailService emailService,
        ICacheService cache,
        ITicketRealtimeNotifier realtime,
        ILogger<SlaBreachMonitorJob> logger)
    {
        _db = db;
        _clock = clock;
        _emailService = emailService;
        _cache = cache;
        _realtime = realtime;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;

        // Cross-tenant background check — explicitly ignores query filters for SLA monitoring only.
        var overdueTickets = await _db.Tickets
            .IgnoreQueryFilters()
            .Where(t =>
                !t.IsDeleted &&
                !t.IsSlaBreached &&
                t.Status != TicketStatus.Resolved &&
                t.Status != TicketStatus.Closed &&
                ((t.FirstRespondedAtUtc == null && t.FirstResponseDueUtc < now) ||
                 (t.ResolvedAtUtc == null && t.ResolutionDueUtc < now)))
            .ToListAsync(cancellationToken);

        if (overdueTickets.Count == 0)
        {
            await _emailService.SendPendingAsync(20, cancellationToken);
            return;
        }

        var affectedOrgIds = overdueTickets.Select(t => t.OrganizationId).Distinct().ToList();
        var adminEmailsByOrg = await _db.Users
            .IgnoreQueryFilters()
            .Where(u => affectedOrgIds.Contains(u.OrganizationId) && u.IsActive && u.Role == UserRole.Admin)
            .GroupBy(u => u.OrganizationId)
            .ToDictionaryAsync(g => g.Key, g => g.Select(u => u.Email).First(), cancellationToken);

        var breachedEvents = new List<Ticket>();
        foreach (var ticket in overdueTickets)
        {
            if (!SlaCalculator.IsBreached(ticket, now))
                continue;

            if (!ticket.MarkSlaBreached(now))
                continue;

            breachedEvents.Add(ticket);

            _db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                OrganizationId = ticket.OrganizationId,
                TicketId = ticket.Id,
                ActorUserId = null,
                ActorName = "SLA Monitor",
                Action = AuditAction.SlaBreached,
                EntityType = nameof(Ticket),
                EntityId = ticket.Id,
                FieldName = "IsSlaBreached",
                OldValue = "False",
                NewValue = "True",
                Summary = $"SLA breached on {ticket.TicketNumber} (detected by background monitor)",
                CreatedAtUtc = now
            });
        }

        if (breachedEvents.Count == 0)
            return;

        await _db.SaveChangesAsync(cancellationToken);

        foreach (var orgId in affectedOrgIds)
        {
            await _cache.InvalidateDashboardAsync(orgId, cancellationToken);
        }

        foreach (var ticket in breachedEvents)
        {
            if (adminEmailsByOrg.TryGetValue(ticket.OrganizationId, out var adminEmail))
            {
                await _emailService.QueueAsync(
                    ticket.OrganizationId,
                    adminEmail,
                    $"[SLA Breach] {ticket.TicketNumber}: {ticket.Title}",
                    $"Ticket {ticket.TicketNumber} ({ticket.Priority}) breached its SLA target at {now:u}.",
                    "SlaBreach",
                    ticket.Id,
                    cancellationToken);
            }

            await _realtime.NotifySlaBreachedAsync(
                ticket.OrganizationId,
                ticket.Id,
                ticket.TicketNumber,
                ticket.Title,
                ticket.Priority.ToString(),
                now,
                cancellationToken);
        }

        await _emailService.SendPendingAsync(20, cancellationToken);

        _logger.LogWarning("SLA monitor marked {Count} ticket(s) breached across {OrgCount} org(s).",
            breachedEvents.Count, affectedOrgIds.Count);
    }
}
