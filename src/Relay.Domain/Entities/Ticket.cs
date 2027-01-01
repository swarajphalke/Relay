using System.ComponentModel.DataAnnotations;
using Relay.Domain.Common;
using Relay.Domain.Enums;
using Relay.Domain.Rules;

namespace Relay.Domain.Entities;

public class Ticket : BaseEntity, ITenantEntity, ISoftDeletable
{
    public Guid OrganizationId { get; set; }
    public string TicketNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;

    public Guid RequesterId { get; set; }
    public Guid? AssigneeId { get; set; }

    public DateTime FirstResponseDueUtc { get; set; }
    public DateTime ResolutionDueUtc { get; set; }
    public DateTime? FirstRespondedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public bool IsSlaBreached { get; set; }
    public DateTime? SlaBreachedAtUtc { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Organization Organization { get; set; } = null!;
    public User Requester { get; set; } = null!;
    public User? Assignee { get; set; }
    public ICollection<TicketComment> Comments { get; set; } = new List<TicketComment>();
    public ICollection<TicketAttachment> Attachments { get; set; } = new List<TicketAttachment>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();

    public void TransitionStatus(TicketStatus nextStatus, DateTime utcNow)
    {
        if (Status == nextStatus)
            return;

        TicketStatusTransitions.EnsureValid(Status, nextStatus);

        var previous = Status;
        Status = nextStatus;
        UpdatedAtUtc = utcNow;

        if (nextStatus == TicketStatus.Resolved && ResolvedAtUtc is null)
        {
            ResolvedAtUtc = utcNow;
        }
        else if (nextStatus == TicketStatus.Closed && ClosedAtUtc is null)
        {
            ClosedAtUtc = utcNow;
            ResolvedAtUtc ??= utcNow;
        }
        else if (previous is TicketStatus.Resolved or TicketStatus.Closed &&
                 nextStatus is TicketStatus.Open or TicketStatus.InProgress or TicketStatus.Waiting)
        {
            ResolvedAtUtc = null;
            ClosedAtUtc = null;
        }
    }

    public void RecordFirstResponse(DateTime utcNow)
    {
        if (FirstRespondedAtUtc is null)
        {
            FirstRespondedAtUtc = utcNow;
            UpdatedAtUtc = utcNow;
        }
    }

    public bool MarkSlaBreached(DateTime utcNow)
    {
        if (IsSlaBreached)
            return false;

        IsSlaBreached = true;
        SlaBreachedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;
        return true;
    }

    public void SoftDelete(DateTime utcNow)
    {
        if (IsDeleted)
            return;

        IsDeleted = true;
        DeletedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;
    }
}
