using System.Text;
using Relay.Application.Abstractions;
using Relay.Application.Common.Exceptions;
using Relay.Application.DTOs.Tickets;
using Relay.Domain.Entities;
using Relay.Domain.Enums;
using Relay.Domain.Rules;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Relay.Application.Services;

public interface ITicketService
{
    Task<PagedResult<TicketListItemDto>> GetTicketsAsync(TicketQuery query, CancellationToken cancellationToken = default);
    Task<TicketDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<TicketDetailDto> CreateAsync(CreateTicketRequest request, CancellationToken cancellationToken = default);
    Task<TicketDetailDto> UpdateAsync(Guid id, UpdateTicketRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CursorPageResult<TicketCommentDto>> GetCommentsAsync(Guid ticketId, string? cursor, int limit = 20, CancellationToken cancellationToken = default);
    Task<TicketCommentDto> AddCommentAsync(Guid ticketId, CreateCommentRequest request, CancellationToken cancellationToken = default);
}

public sealed class TicketService : ITicketService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantProvider _tenantProvider;
    private readonly IDateTimeProvider _clock;
    private readonly ICacheService _cache;
    private readonly ITicketRealtimeNotifier _realtime;
    private readonly IValidator<CreateTicketRequest> _createValidator;
    private readonly IValidator<UpdateTicketRequest> _updateValidator;
    private readonly IValidator<CreateCommentRequest> _commentValidator;

    public TicketService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantProvider tenantProvider,
        IDateTimeProvider clock,
        ICacheService cache,
        ITicketRealtimeNotifier realtime,
        IValidator<CreateTicketRequest> createValidator,
        IValidator<UpdateTicketRequest> updateValidator,
        IValidator<CreateCommentRequest> commentValidator)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantProvider = tenantProvider;
        _clock = clock;
        _cache = cache;
        _realtime = realtime;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _commentValidator = commentValidator;
    }

    public async Task<PagedResult<TicketListItemDto>> GetTicketsAsync(TicketQuery query, CancellationToken cancellationToken = default)
    {
        var (userId, orgId, role) = RequireContext();
        var now = _clock.UtcNow;

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var q = _db.Tickets
            .AsNoTracking()
            .Include(t => t.Requester)
            .Include(t => t.Assignee)
            .AsQueryable();

        // Customers can only view their own tickets.
        if (role == UserRole.Customer)
        {
            q = q.Where(t => t.RequesterId == userId);
        }

        if (query.Status.HasValue)
            q = q.Where(t => t.Status == query.Status.Value);

        if (query.Priority.HasValue)
            q = q.Where(t => t.Priority == query.Priority.Value);

        if (!string.IsNullOrWhiteSpace(query.AssigneeFilter))
        {
            var af = query.AssigneeFilter.Trim();
            if (af.Equals("me", StringComparison.OrdinalIgnoreCase))
                q = q.Where(t => t.AssigneeId == userId);
            else if (af.Equals("unassigned", StringComparison.OrdinalIgnoreCase))
                q = q.Where(t => t.AssigneeId == null);
            else if (Guid.TryParse(af, out var assigneeId))
                q = q.Where(t => t.AssigneeId == assigneeId);
        }

        if (!string.IsNullOrWhiteSpace(query.SlaState))
        {
            var threshold = now.AddMinutes(SlaCalculator.DefaultAtRiskThresholdMinutes);
            q = query.SlaState.Trim().ToLowerInvariant() switch
            {
                "breached" => q.Where(t => t.IsSlaBreached ||
                    (t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed &&
                     ((t.FirstRespondedAtUtc == null && t.FirstResponseDueUtc < now) ||
                      (t.ResolvedAtUtc == null && t.ResolutionDueUtc < now)))),
                "at_risk" => q.Where(t => !t.IsSlaBreached &&
                    t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed &&
                    ((t.FirstRespondedAtUtc == null && t.FirstResponseDueUtc >= now && t.FirstResponseDueUtc <= threshold) ||
                     (t.FirstRespondedAtUtc != null && t.ResolutionDueUtc >= now && t.ResolutionDueUtc <= threshold))),
                "on_track" => q.Where(t => !t.IsSlaBreached &&
                    t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed &&
                    ((t.FirstRespondedAtUtc == null && t.FirstResponseDueUtc > threshold) ||
                     (t.FirstRespondedAtUtc != null && t.ResolutionDueUtc > threshold))),
                "met" => q.Where(t => !t.IsSlaBreached && (t.Status == TicketStatus.Resolved || t.Status == TicketStatus.Closed)),
                _ => q
            };
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(t =>
                t.TicketNumber.Contains(term) ||
                t.Title.Contains(term) ||
                t.Requester.FullName.Contains(term));
        }

        var isAsc = string.Equals(query.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
        q = (query.SortBy?.ToLowerInvariant(), isAsc) switch
        {
            ("createdat", true) => q.OrderBy(t => t.CreatedAtUtc),
            ("createdat", false) => q.OrderByDescending(t => t.CreatedAtUtc),
            ("priority", true) => q.OrderBy(t => t.Priority).ThenByDescending(t => t.CreatedAtUtc),
            ("priority", false) => q.OrderByDescending(t => t.Priority).ThenByDescending(t => t.CreatedAtUtc),
            ("status", true) => q.OrderBy(t => t.Status).ThenByDescending(t => t.CreatedAtUtc),
            ("status", false) => q.OrderByDescending(t => t.Status).ThenByDescending(t => t.CreatedAtUtc),
            ("ticketnumber", true) => q.OrderBy(t => t.TicketNumber),
            ("ticketnumber", false) => q.OrderByDescending(t => t.TicketNumber),
            ("sladue", true) => q.OrderBy(t => t.FirstRespondedAtUtc == null ? t.FirstResponseDueUtc : t.ResolutionDueUtc),
            ("sladue", false) => q.OrderByDescending(t => t.FirstRespondedAtUtc == null ? t.FirstResponseDueUtc : t.ResolutionDueUtc),
            ("updatedat", true) => q.OrderBy(t => t.UpdatedAtUtc ?? t.CreatedAtUtc),
            _ => q.OrderByDescending(t => t.UpdatedAtUtc ?? t.CreatedAtUtc)
        };

        var totalCount = await q.CountAsync(cancellationToken);
        var hideInternal = role == UserRole.Customer;

        var rows = await q
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new
            {
                Ticket = t,
                CommentCount = t.Comments.Count(c => !hideInternal || !c.IsInternalNote),
                AttachmentCount = t.Attachments.Count
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(r => MapListItem(r.Ticket, r.CommentCount, r.AttachmentCount, now))
            .ToList();

        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        return new PagedResult<TicketListItemDto>(items, totalCount, page, pageSize, totalPages);
    }

    public async Task<TicketDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var (userId, _, role) = RequireContext();
        var ticket = await LoadTicketDetailEntityAsync(id, cancellationToken);

        if (role == UserRole.Customer && ticket.RequesterId != userId)
            throw new ForbiddenException("You do not have permission to view this ticket.");

        var hideInternal = role == UserRole.Customer;
        var commentCount = await _db.TicketComments
            .CountAsync(c => c.TicketId == id && (!hideInternal || !c.IsInternalNote), cancellationToken);

        return MapDetail(ticket, commentCount, hideInternal, _clock.UtcNow);
    }

    public async Task<TicketDetailDto> CreateAsync(CreateTicketRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(_createValidator, request, cancellationToken);
        var (userId, orgId, role) = RequireContext();
        var now = _clock.UtcNow;

        var org = await _db.Organizations.FirstOrDefaultAsync(o => o.Id == orgId, cancellationToken)
            ?? throw new NotFoundException("Organization not found.");

        var policy = await _db.SlaPolicies
            .FirstOrDefaultAsync(p => p.Priority == request.Priority && p.IsActive, cancellationToken);

        var (frDue, resDue) = policy is not null
            ? SlaCalculator.CalculateDueDates(now, policy)
            : (now.AddHours(2), now.AddHours(24));

        Guid? assigneeId = null;
        User? assignee = null;
        if (request.AssigneeId.HasValue && role is UserRole.Agent or UserRole.Admin)
        {
            assignee = await _db.Users.FirstOrDefaultAsync(
                u => u.Id == request.AssigneeId.Value && u.IsActive && u.Role != UserRole.Customer,
                cancellationToken)
                ?? throw new NotFoundException("Assignee not found or is not an active agent.");
            assigneeId = assignee.Id;
        }

        var ticketNumber = $"{org.TicketPrefix}-{org.NextTicketSequence}";
        org.NextTicketSequence++;

        var ticket = new Ticket
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            TicketNumber = ticketNumber,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Status = TicketStatus.Open,
            Priority = request.Priority,
            RequesterId = userId,
            AssigneeId = assigneeId,
            FirstResponseDueUtc = frDue,
            ResolutionDueUtc = resDue,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        var actorName = _currentUser.FullName ?? _currentUser.Email ?? "User";

        _db.Tickets.Add(ticket);
        _db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            TicketId = ticket.Id,
            ActorUserId = userId,
            ActorName = actorName,
            Action = AuditAction.Created,
            EntityType = nameof(Ticket),
            EntityId = ticket.Id,
            NewValue = $"{ticket.Priority} · {ticket.Status}",
            Summary = $"Created ticket {ticket.TicketNumber} ({ticket.Priority})",
            CreatedAtUtc = now
        });

        if (assignee is not null)
        {
            _db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                OrganizationId = orgId,
                TicketId = ticket.Id,
                ActorUserId = userId,
                ActorName = actorName,
                Action = AuditAction.Assigned,
                EntityType = nameof(Ticket),
                EntityId = ticket.Id,
                FieldName = "Assignee",
                NewValue = assignee.FullName,
                Summary = $"Assigned {ticket.TicketNumber} to {assignee.FullName}",
                CreatedAtUtc = now
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.InvalidateDashboardAsync(orgId, cancellationToken);

        var loaded = await LoadTicketDetailEntityAsync(ticket.Id, cancellationToken);
        var listItem = MapListItem(loaded, 0, 0, now);
        await _realtime.NotifyTicketCreatedAsync(orgId, listItem, cancellationToken);

        return MapDetail(loaded, 0, role == UserRole.Customer, now);
    }

    public async Task<TicketDetailDto> UpdateAsync(Guid id, UpdateTicketRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(_updateValidator, request, cancellationToken);
        var (userId, orgId, role) = RequireContext();

        if (role == UserRole.Customer)
            throw new ForbiddenException("Only agents and admins can modify ticket metadata.");

        var ticket = await _db.Tickets
            .Include(t => t.Assignee)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException("Ticket not found.");

        EnsureRowVersionMatches(ticket.RowVersion, request.RowVersion);

        var now = _clock.UtcNow;
        var actorName = _currentUser.FullName ?? _currentUser.Email ?? "Agent";
        var newAudits = new List<AuditLog>();

        if (!string.IsNullOrWhiteSpace(request.Title) && request.Title.Trim() != ticket.Title)
        {
            var old = ticket.Title;
            ticket.Title = request.Title.Trim();
            newAudits.Add(BuildAudit(orgId, ticket.Id, userId, actorName, AuditAction.Updated, "Title", old, ticket.Title, "Updated ticket title", now));
        }

        if (!string.IsNullOrWhiteSpace(request.Description) && request.Description.Trim() != ticket.Description)
        {
            ticket.Description = request.Description.Trim();
            newAudits.Add(BuildAudit(orgId, ticket.Id, userId, actorName, AuditAction.Updated, "Description", null, null, "Updated ticket description", now));
        }

        if (request.Priority.HasValue && request.Priority.Value != ticket.Priority)
        {
            var oldPriority = ticket.Priority;
            ticket.Priority = request.Priority.Value;

            // Recalculate due dates when priority changes if ticket is still open.
            if (ticket.Status is not (TicketStatus.Resolved or TicketStatus.Closed))
            {
                var policy = await _db.SlaPolicies
                    .FirstOrDefaultAsync(p => p.Priority == ticket.Priority && p.IsActive, cancellationToken);
                if (policy is not null)
                {
                    var (frDue, resDue) = SlaCalculator.CalculateDueDates(ticket.CreatedAtUtc, policy);
                    ticket.FirstResponseDueUtc = frDue;
                    ticket.ResolutionDueUtc = resDue;
                }
            }

            newAudits.Add(BuildAudit(orgId, ticket.Id, userId, actorName, AuditAction.PriorityChanged, "Priority", oldPriority.ToString(), ticket.Priority.ToString(), $"Changed priority from {oldPriority} to {ticket.Priority}", now));
        }

        if (request.Status.HasValue && request.Status.Value != ticket.Status)
        {
            var oldStatus = ticket.Status;
            ticket.TransitionStatus(request.Status.Value, now);
            newAudits.Add(BuildAudit(orgId, ticket.Id, userId, actorName, AuditAction.StatusChanged, "Status", oldStatus.ToString(), ticket.Status.ToString(), $"Changed status from {oldStatus} to {ticket.Status}", now));
        }

        if (request.ClearAssignee)
        {
            if (ticket.AssigneeId.HasValue)
            {
                var oldName = ticket.Assignee?.FullName ?? ticket.AssigneeId.Value.ToString();
                ticket.AssigneeId = null;
                ticket.Assignee = null;
                newAudits.Add(BuildAudit(orgId, ticket.Id, userId, actorName, AuditAction.Unassigned, "Assignee", oldName, null, $"Unassigned {ticket.TicketNumber}", now));
            }
        }
        else if (request.AssigneeId.HasValue && request.AssigneeId.Value != ticket.AssigneeId)
        {
            var newAssignee = await _db.Users.FirstOrDefaultAsync(
                u => u.Id == request.AssigneeId.Value && u.IsActive && u.Role != UserRole.Customer,
                cancellationToken)
                ?? throw new NotFoundException("Assignee not found or is not an active agent.");

            var oldName = ticket.Assignee?.FullName;
            ticket.AssigneeId = newAssignee.Id;
            ticket.Assignee = newAssignee;
            newAudits.Add(BuildAudit(orgId, ticket.Id, userId, actorName, AuditAction.Assigned, "Assignee", oldName, newAssignee.FullName, $"Assigned {ticket.TicketNumber} to {newAssignee.FullName}", now));
        }

        if (newAudits.Count == 0)
        {
            var currentLoaded = await LoadTicketDetailEntityAsync(id, cancellationToken);
            var count = await _db.TicketComments.CountAsync(c => c.TicketId == id, cancellationToken);
            return MapDetail(currentLoaded, count, false, now);
        }

        ticket.UpdatedAtUtc = now;
        _db.AuditLogs.AddRange(newAudits);

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.InvalidateDashboardAsync(orgId, cancellationToken);

        var reloaded = await LoadTicketDetailEntityAsync(id, cancellationToken);
        var commentCount = await _db.TicketComments.CountAsync(c => c.TicketId == id, cancellationToken);
        var detailDto = MapDetail(reloaded, commentCount, false, now);

        await _realtime.NotifyTicketUpdatedAsync(orgId, detailDto, cancellationToken);
        return detailDto;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var (userId, orgId, role) = RequireContext();
        if (role != UserRole.Admin)
            throw new ForbiddenException("Only admins can delete tickets.");

        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException("Ticket not found.");

        var now = _clock.UtcNow;
        ticket.SoftDelete(now);

        _db.AuditLogs.Add(BuildAudit(
            orgId, ticket.Id, userId, _currentUser.FullName ?? "Admin",
            AuditAction.Deleted, "IsDeleted", "False", "True",
            $"Soft-deleted ticket {ticket.TicketNumber}", now));

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.InvalidateDashboardAsync(orgId, cancellationToken);
    }

    public async Task<CursorPageResult<TicketCommentDto>> GetCommentsAsync(
        Guid ticketId,
        string? cursor,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var (userId, _, role) = RequireContext();
        var take = Math.Clamp(limit, 1, 50);

        var ticket = await _db.Tickets
            .AsNoTracking()
            .Select(t => new { t.Id, t.RequesterId })
            .FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken)
            ?? throw new NotFoundException("Ticket not found.");

        if (role == UserRole.Customer && ticket.RequesterId != userId)
            throw new ForbiddenException("You do not have permission to view this ticket.");

        var query = _db.TicketComments
            .AsNoTracking()
            .Include(c => c.Author)
            .Where(c => c.TicketId == ticketId);

        if (role == UserRole.Customer)
            query = query.Where(c => !c.IsInternalNote);

        // Cursor-based pagination descending from newest so clients can load older history cleanly.
        if (TryDecodeCursor(cursor, out var cursorTicks, out var cursorId))
        {
            var cursorTime = new DateTime(cursorTicks, DateTimeKind.Utc);
            query = query.Where(c =>
                c.CreatedAtUtc < cursorTime ||
                (c.CreatedAtUtc == cursorTime && c.Id.CompareTo(cursorId) < 0));
        }

        var rows = await query
            .OrderByDescending(c => c.CreatedAtUtc)
            .ThenByDescending(c => c.Id)
            .Take(take + 1)
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > take;
        if (hasMore)
            rows.RemoveAt(rows.Count - 1);

        var nextCursor = hasMore && rows.Count > 0
            ? EncodeCursor(rows[^1].CreatedAtUtc, rows[^1].Id)
            : null;

        // Return chronological order for natural thread rendering.
        rows.Reverse();
        var items = rows.Select(MapComment).ToList();

        return new CursorPageResult<TicketCommentDto>(items, nextCursor, hasMore);
    }

    public async Task<TicketCommentDto> AddCommentAsync(
        Guid ticketId,
        CreateCommentRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateAsync(_commentValidator, request, cancellationToken);
        var (userId, orgId, role) = RequireContext();

        var ticket = await _db.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken)
            ?? throw new NotFoundException("Ticket not found.");

        if (role == UserRole.Customer)
        {
            if (ticket.RequesterId != userId)
                throw new ForbiddenException("You do not have permission to comment on this ticket.");
            if (request.IsInternalNote)
                throw new ForbiddenException("Customers cannot create internal notes.");
        }

        var author = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException("User not found.");

        var now = _clock.UtcNow;
        var comment = new TicketComment
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            TicketId = ticketId,
            AuthorId = userId,
            Body = request.Body.Trim(),
            IsInternalNote = request.IsInternalNote,
            CreatedAtUtc = now
        };

        // First public reply by an agent/admin satisfies FirstResponse SLA.
        if (!request.IsInternalNote && role is UserRole.Agent or UserRole.Admin)
        {
            ticket.RecordFirstResponse(now);
        }

        ticket.UpdatedAtUtc = now;

        _db.TicketComments.Add(comment);
        _db.AuditLogs.Add(BuildAudit(
            orgId,
            ticket.Id,
            userId,
            author.FullName,
            request.IsInternalNote ? AuditAction.InternalNoteAdded : AuditAction.CommentAdded,
            null,
            null,
            null,
            request.IsInternalNote
                ? $"Added internal note on {ticket.TicketNumber}"
                : $"Posted reply on {ticket.TicketNumber}",
            now));

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.InvalidateDashboardAsync(orgId, cancellationToken);

        var dto = new TicketCommentDto(
            comment.Id,
            comment.TicketId,
            MapUserSummary(author),
            comment.Body,
            comment.IsInternalNote,
            comment.CreatedAtUtc);

        await _realtime.NotifyCommentAddedAsync(orgId, ticketId, dto, cancellationToken);
        return dto;
    }

    private async Task<Ticket> LoadTicketDetailEntityAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _db.Tickets
            .AsNoTracking()
            .Include(t => t.Requester)
            .Include(t => t.Assignee)
            .Include(t => t.Attachments)
                .ThenInclude(a => a.UploadedBy)
            .Include(t => t.AuditLogs)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException("Ticket not found.");
    }

    private (Guid UserId, Guid OrgId, UserRole Role) RequireContext()
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null || _currentUser.Role is null || !_tenantProvider.HasTenant)
            throw new UnauthorizedException("Authentication required.");

        return (_currentUser.UserId.Value, _tenantProvider.OrganizationId!.Value, _currentUser.Role.Value);
    }

    private static void EnsureRowVersionMatches(byte[] current, string clientBase64)
    {
        byte[] clientBytes;
        try
        {
            clientBytes = Convert.FromBase64String(clientBase64);
        }
        catch (FormatException)
        {
            throw new ConflictException("Invalid RowVersion concurrency token. Please reload the ticket.", "concurrency_conflict");
        }

        if (!current.SequenceEqual(clientBytes))
        {
            throw new ConflictException(
                "This ticket was updated by another team member. Reload the latest version before saving your changes.",
                "concurrency_conflict");
        }
    }

    public static TicketListItemDto MapListItem(Ticket t, int commentCount, int attachmentCount, DateTime now) =>
        new(
            t.Id,
            t.TicketNumber,
            t.Title,
            t.Status.ToString(),
            t.Priority.ToString(),
            MapUserSummary(t.Requester),
            t.Assignee is null ? null : MapUserSummary(t.Assignee),
            t.FirstResponseDueUtc,
            t.ResolutionDueUtc,
            t.FirstRespondedAtUtc,
            t.ResolvedAtUtc,
            t.IsSlaBreached,
            SlaCalculator.EvaluateState(t, now).ToString(),
            commentCount,
            attachmentCount,
            t.CreatedAtUtc,
            t.UpdatedAtUtc,
            Convert.ToBase64String(t.RowVersion));

    private static TicketDetailDto MapDetail(Ticket t, int commentCount, bool hideInternalAudits, DateTime now)
    {
        var audits = t.AuditLogs
            .Where(a => !hideInternalAudits || a.Action != AuditAction.InternalNoteAdded)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Select(a => new AuditLogDto(
                a.Id, a.TicketId, a.ActorName, a.Action.ToString(), a.EntityType,
                a.FieldName, a.OldValue, a.NewValue, a.Summary, a.CreatedAtUtc))
            .ToList();

        var attachments = t.Attachments
            .OrderByDescending(a => a.CreatedAtUtc)
            .Select(a => new TicketAttachmentDto(
                a.Id, a.TicketId, a.FileName, a.ContentType, a.SizeBytes,
                MapUserSummary(a.UploadedBy), a.CreatedAtUtc))
            .ToList();

        return new TicketDetailDto(
            t.Id,
            t.OrganizationId,
            t.TicketNumber,
            t.Title,
            t.Description,
            t.Status.ToString(),
            t.Priority.ToString(),
            MapUserSummary(t.Requester),
            t.Assignee is null ? null : MapUserSummary(t.Assignee),
            t.FirstResponseDueUtc,
            t.ResolutionDueUtc,
            t.FirstRespondedAtUtc,
            t.ResolvedAtUtc,
            t.ClosedAtUtc,
            t.IsSlaBreached,
            SlaCalculator.EvaluateState(t, now).ToString(),
            TicketStatusTransitions.GetAllowedTransitions(t.Status).Select(s => s.ToString()).ToList(),
            commentCount,
            attachments,
            audits,
            t.CreatedAtUtc,
            t.UpdatedAtUtc,
            Convert.ToBase64String(t.RowVersion));
    }

    private static TicketCommentDto MapComment(TicketComment c) =>
        new(c.Id, c.TicketId, MapUserSummary(c.Author), c.Body, c.IsInternalNote, c.CreatedAtUtc);

    public static UserSummaryDto MapUserSummary(User u) =>
        new(u.Id, u.FullName, u.Email, u.Role.ToString(), u.JobTitle);

    private static AuditLog BuildAudit(
        Guid orgId, Guid ticketId, Guid? actorId, string actorName,
        AuditAction action, string? field, string? oldVal, string? newVal, string summary, DateTime now) =>
        new()
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            TicketId = ticketId,
            ActorUserId = actorId,
            ActorName = actorName,
            Action = action,
            EntityType = nameof(Ticket),
            EntityId = ticketId,
            FieldName = field,
            OldValue = oldVal,
            NewValue = newVal,
            Summary = summary,
            CreatedAtUtc = now
        };

    private static string EncodeCursor(DateTime utcTime, Guid id)
    {
        var raw = $"{utcTime.Ticks}:{id:N}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    private static bool TryDecodeCursor(string? cursor, out long ticks, out Guid id)
    {
        ticks = 0;
        id = Guid.Empty;
        if (string.IsNullOrWhiteSpace(cursor)) return false;

        try
        {
            var padded = cursor.Replace('-', '+').Replace('_', '/');
            padded = padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=');
            var raw = Encoding.UTF8.GetString(Convert.FromBase64String(padded));
            var parts = raw.Split(':');
            return parts.Length == 2 && long.TryParse(parts[0], out ticks) && Guid.TryParseExact(parts[1], "N", out id);
        }
        catch
        {
            return false;
        }
    }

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
}
