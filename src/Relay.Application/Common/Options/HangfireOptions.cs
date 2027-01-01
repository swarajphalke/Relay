namespace Relay.Application.Common.Options;

public sealed class HangfireOptions
{
    public const string SectionName = "Hangfire";

    public bool Enabled { get; set; } = true;
    public bool EnableDashboard { get; set; } = true;
}
