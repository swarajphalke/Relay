using Relay.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Relay.Application.Abstractions;

public interface IApplicationDbContext
{
    DbSet<Organization> Organizations { get; }
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<SlaPolicy> SlaPolicies { get; }
    DbSet<Ticket> Tickets { get; }
    DbSet<TicketComment> TicketComments { get; }
    DbSet<TicketAttachment> TicketAttachments { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<EmailOutboxMessage> EmailOutboxMessages { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
