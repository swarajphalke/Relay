namespace Relay.Application.Abstractions;

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan absoluteExpiration, CancellationToken cancellationToken = default);
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
    Task InvalidateDashboardAsync(Guid organizationId, CancellationToken cancellationToken = default);
}

public static class CacheKeys
{
    public static string DashboardSummary(Guid organizationId) => $"dashboard:summary:{organizationId:N}";
}
