using Relay.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Relay.Infrastructure.Persistence.Configurations;

public sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("Tickets");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TicketNumber).IsRequired().HasMaxLength(32);
        builder.Property(x => x.Title).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).IsRequired().HasMaxLength(4000);
        builder.Property(x => x.Status).HasConversion<string>().IsRequired().HasMaxLength(32);
        builder.Property(x => x.Priority).HasConversion<string>().IsRequired().HasMaxLength(32);

        builder.Property(x => x.RowVersion)
            .IsRowVersion()
            .IsConcurrencyToken();

        builder.HasIndex(x => new { x.OrganizationId, x.TicketNumber }).IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.Status, x.Priority, x.CreatedAtUtc })
            .IsDescending(false, false, false, true);
        builder.HasIndex(x => new { x.OrganizationId, x.AssigneeId, x.Status });
        builder.HasIndex(x => new { x.OrganizationId, x.RequesterId, x.CreatedAtUtc })
            .IsDescending(false, false, true);

        builder.HasOne(x => x.Organization)
            .WithMany(o => o.Tickets)
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Requester)
            .WithMany(u => u.RequestedTickets)
            .HasForeignKey(x => x.RequesterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Assignee)
            .WithMany(u => u.AssignedTickets)
            .HasForeignKey(x => x.AssigneeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
