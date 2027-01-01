namespace Relay.Application.Common.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "Relay.Api";
    public string Audience { get; set; } = "Relay.Client";
    public string SecretKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
    public string RefreshCookieName { get; set; } = "relay_refresh";
    public bool RequireHttpsCookie { get; set; } = true;
    public bool CrossSiteCookie { get; set; }
}
