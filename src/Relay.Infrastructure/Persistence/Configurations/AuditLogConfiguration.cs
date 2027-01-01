using Relay.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Relay.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ActorName).IsRequired().HasMaxLength(120);
        builder.Property(x => x.Action).HasConversion<string>().IsRequired().HasMaxLength(40);
        builder.Property(x => x.EntityType).IsRequired().HasMaxLength(64);
        builder.Property(x => x.FieldName).HasMaxLength(64);
        builder.Property(x => x.OldValue).HasMaxLength(500);
        builder.Property(x => x.NewValue).HasMaxLength(500);
        builder.Property(x => x.Summary).IsRequired().HasMaxLength(500);

        builder.HasIndex(x => new { x.TicketId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.OrganizationId, x.CreatedAtUtc })
            .IsDescending(false, true);

        builder.HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Ticket)
            .WithMany(t => t.AuditLogs)
            .HasForeignKey(x => x.TicketId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ActorUser)
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
