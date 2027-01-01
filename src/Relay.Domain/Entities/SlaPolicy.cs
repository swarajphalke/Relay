using Relay.Domain.Common;
using Relay.Domain.Enums;

namespace Relay.Domain.Entities;

public class SlaPolicy : BaseEntity, ITenantEntity
{
    public Guid OrganizationId { get; set; }
    public TicketPriority Priority { get; set; }
    public string Name { get; set; } = string.Empty;
    public int FirstResponseMinutes { get; set; }
    public int ResolutionMinutes { get; set; }
    public bool IsActive { get; set; } = true;

    public Organization Organization { get; set; } = null!;
}
