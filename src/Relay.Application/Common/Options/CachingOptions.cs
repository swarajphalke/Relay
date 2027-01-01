namespace Relay.Application.Common.Options;

public sealed class CachingOptions
{
    public const string SectionName = "Caching";

    public string? RedisConnectionString { get; set; }
    public string InstanceName { get; set; } = "Relay:";
}
