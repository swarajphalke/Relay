using Relay.Domain.Enums;

namespace Relay.Application.DTOs.Tickets;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages);

public sealed record CursorPageResult<T>(
    IReadOnlyList<T> Items,
    string? NextCursor,
    bool HasMore);

public sealed record UserSummaryDto(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    string? JobTitle);

public sealed record TicketQuery(
    string? Search = null,
    TicketStatus? Status = null,
    TicketPriority? Priority = null,
    string? AssigneeFilter = null, // "me", "unassigned", or Guid
    string? SlaState = null,       // "on_track", "at_risk", "breached", "met"
    string? SortBy = "updatedAt",
    string? SortDir = "desc",
    int Page = 1,
    int PageSize = 20);

public sealed record TicketListItemDto(
    Guid Id,
    string TicketNumber,
    string Title,
    string Status,
    string Priority,
    UserSummaryDto Requester,
    UserSummaryDto? Assignee,
    DateTime FirstResponseDueUtc,
    DateTime ResolutionDueUtc,
    DateTime? FirstRespondedAtUtc,
    DateTime? ResolvedAtUtc,
    bool IsSlaBreached,
    string SlaHealth,
    int CommentCount,
    int AttachmentCount,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    string RowVersion);

public sealed record TicketDetailDto(
    Guid Id,
    Guid OrganizationId,
    string TicketNumber,
    string Title,
    string Description,
    string Status,
    string Priority,
    UserSummaryDto Requester,
    UserSummaryDto? Assignee,
    DateTime FirstResponseDueUtc,
    DateTime ResolutionDueUtc,
    DateTime? FirstRespondedAtUtc,
    DateTime? ResolvedAtUtc,
    DateTime? ClosedAtUtc,
    bool IsSlaBreached,
    string SlaHealth,
    IReadOnlyList<string> AllowedTransitions,
    int CommentCount,
    IReadOnlyList<TicketAttachmentDto> Attachments,
    IReadOnlyList<AuditLogDto> AuditLogs,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    string RowVersion);

public sealed record CreateTicketRequest(
    string Title,
    string Description,
    TicketPriority Priority = TicketPriority.Medium,
    Guid? AssigneeId = null);

public sealed record UpdateTicketRequest(
    string RowVersion,
    string? Title = null,
    string? Description = null,
    TicketStatus? Status = null,
    TicketPriority? Priority = null,
    Guid? AssigneeId = null,
    bool ClearAssignee = false);

public sealed record TicketCommentDto(
    Guid Id,
    Guid TicketId,
    UserSummaryDto Author,
    string Body,
    bool IsInternalNote,
    DateTime CreatedAtUtc);

public sealed record CreateCommentRequest(
    string Body,
    bool IsInternalNote = false);

public sealed record TicketAttachmentDto(
    Guid Id,
    Guid TicketId,
    string FileName,
    string ContentType,
    long SizeBytes,
    UserSummaryDto UploadedBy,
    DateTime CreatedAtUtc);

public sealed record AuditLogDto(
    Guid Id,
    Guid? TicketId,
    string ActorName,
    string Action,
    string EntityType,
    string? FieldName,
    string? OldValue,
    string? NewValue,
    string Summary,
    DateTime CreatedAtUtc);
