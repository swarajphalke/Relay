using Relay.Domain.Common;

namespace Relay.Domain.Entities;

public class RefreshToken : BaseEntity, ITenantEntity
{
    public Guid OrganizationId { get; set; }
    public Guid UserId { get; set; }
    public Guid TokenFamilyId { get; set; } = Guid.NewGuid();
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? RevokedReason { get; set; }
    public string? ReplacedByTokenHash { get; set; }
    public string? CreatedByIp { get; set; }
    public string? UserAgent { get; set; }

    public bool IsExpired(DateTime utcNow) => utcNow >= ExpiresAtUtc;
    public bool IsRevoked => RevokedAtUtc.HasValue;
    public bool IsActive(DateTime utcNow) => !IsRevoked && !IsExpired(utcNow);

    public void Revoke(DateTime utcNow, string reason, string? replacedByTokenHash = null)
    {
        if (RevokedAtUtc.HasValue)
            return;

        RevokedAtUtc = utcNow;
        RevokedReason = reason;
        ReplacedByTokenHash = replacedByTokenHash;
        UpdatedAtUtc = utcNow;
    }

    public Organization Organization { get; set; } = null!;
    public User User { get; set; } = null!;
}
