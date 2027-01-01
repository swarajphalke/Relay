using Relay.Domain.Common;

namespace Relay.Domain.Entities;

public class TicketComment : BaseEntity, ITenantEntity
{
    public Guid OrganizationId { get; set; }
    public Guid TicketId { get; set; }
    public Guid AuthorId { get; set; }
    public string Body { get; set; } = string.Empty;
    public bool IsInternalNote { get; set; }

    public Organization Organization { get; set; } = null!;
    public Ticket Ticket { get; set; } = null!;
    public User Author { get; set; } = null!;
}
