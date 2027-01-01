using Relay.Domain.Common;

namespace Relay.Domain.Entities;

public class Organization : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string TicketPrefix { get; set; } = "DF";
    public int NextTicketSequence { get; set; } = 1001;
    public bool IsActive { get; set; } = true;

    public ICollection<User> Users { get; set; } = new List<User>();
    public ICollection<SlaPolicy> SlaPolicies { get; set; } = new List<SlaPolicy>();
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}
