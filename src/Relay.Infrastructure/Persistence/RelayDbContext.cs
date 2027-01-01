using Relay.Application.Abstractions;
using Relay.Domain.Common;
using Relay.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Relay.Infrastructure.Persistence;

public sealed class RelayDbContext : DbContext, IApplicationDbContext
{
    private readonly ITenantProvider _tenantProvider;
    private readonly IDateTimeProvider _clock;

    public RelayDbContext(
        DbContextOptions<RelayDbContext> options,
        ITenantProvider tenantProvider,
        IDateTimeProvider clock)
        : base(options)
    {
        _tenantProvider = tenantProvider;
        _clock = clock;
    }

    // Referenced inside HasQueryFilter so EF Core parameterizes per DbContext instance (fail-closed when null).
    public Guid? CurrentOrganizationId => _tenantProvider.OrganizationId;

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<SlaPolicy> SlaPolicies => Set<SlaPolicy>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<TicketAttachment> TicketAttachments => Set<TicketAttachment>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<EmailOutboxMessage> EmailOutboxMessages => Set<EmailOutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RelayDbContext).Assembly);

        // Enforce strict tenant isolation via EF Core Global Query Filters (fail-closed if no tenant).
        modelBuilder.Entity<User>()
            .HasQueryFilter(e => e.OrganizationId == CurrentOrganizationId);

        modelBuilder.Entity<RefreshToken>()
            .HasQueryFilter(e => e.OrganizationId == CurrentOrganizationId);

        modelBuilder.Entity<SlaPolicy>()
            .HasQueryFilter(e => e.OrganizationId == CurrentOrganizationId);

        // Combine soft-delete + tenant isolation on Tickets (EF Core allows one filter per entity).
        modelBuilder.Entity<Ticket>()
            .HasQueryFilter(e => !e.IsDeleted && e.OrganizationId == CurrentOrganizationId);

        modelBuilder.Entity<TicketComment>()
            .HasQueryFilter(e => e.OrganizationId == CurrentOrganizationId);

        modelBuilder.Entity<TicketAttachment>()
            .HasQueryFilter(e => e.OrganizationId == CurrentOrganizationId);

        modelBuilder.Entity<AuditLog>()
            .HasQueryFilter(e => e.OrganizationId == CurrentOrganizationId);

        modelBuilder.Entity<EmailOutboxMessage>()
            .HasQueryFilter(e => e.OrganizationId == CurrentOrganizationId);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditAndTenantConventions();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        ApplyAuditAndTenantConventions();
        return base.SaveChanges();
    }

    private void ApplyAuditAndTenantConventions()
    {
        var now = _clock.UtcNow;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added && entry.Entity.CreatedAtUtc == default)
            {
                entry.Entity.CreatedAtUtc = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
            }
        }

        if (_tenantProvider.HasTenant && _tenantProvider.OrganizationId.HasValue)
        {
            var tenantId = _tenantProvider.OrganizationId.Value;
            foreach (var entry in ChangeTracker.Entries<ITenantEntity>())
            {
                if (entry.State == EntityState.Added && entry.Entity.OrganizationId == Guid.Empty)
                {
                    entry.Entity.OrganizationId = tenantId;
                }
            }
        }
    }
}
