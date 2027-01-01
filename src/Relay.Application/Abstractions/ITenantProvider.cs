namespace Relay.Application.Abstractions;

public interface ITenantProvider
{
    Guid? OrganizationId { get; }
    bool HasTenant => OrganizationId.HasValue && OrganizationId.Value != Guid.Empty;
}
