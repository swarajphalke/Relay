using Relay.Domain.Common;

namespace Relay.Domain.Entities;

public class TicketAttachment : BaseEntity, ITenantEntity
{
    public Guid OrganizationId { get; set; }
    public Guid TicketId { get; set; }
    public Guid UploadedById { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }

    public Organization Organization { get; set; } = null!;
    public Ticket Ticket { get; set; } = null!;
    public User UploadedBy { get; set; } = null!;
}
