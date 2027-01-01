using Relay.Domain.Common;
using Relay.Domain.Enums;

namespace Relay.Domain.Entities;

public class EmailOutboxMessage : BaseEntity, ITenantEntity
{
    public Guid OrganizationId { get; set; }
    public string ToEmail { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public EmailOutboxStatus Status { get; set; } = EmailOutboxStatus.Pending;
    public int AttemptCount { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public string? LastError { get; set; }
    public string? CorrelationType { get; set; }
    public Guid? CorrelationId { get; set; }

    public Organization Organization { get; set; } = null!;
}
