using Relay.Domain.Common;
using Relay.Domain.Enums;

namespace Relay.Domain.Entities;

public class AuditLog : BaseEntity, ITenantEntity
{
    public Guid OrganizationId { get; set; }
    public Guid? TicketId { get; set; }
    public Guid? ActorUserId { get; set; }
    public string ActorName { get; set; } = "System";
    public AuditAction Action { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string? FieldName { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string Summary { get; set; } = string.Empty;

    public Organization Organization { get; set; } = null!;
    public Ticket? Ticket { get; set; }
    public User? ActorUser { get; set; }
}
