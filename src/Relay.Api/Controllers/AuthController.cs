using Relay.Application.Common.Options;
using Relay.Application.DTOs.Auth;
using Relay.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Relay.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly JwtOptions _jwtOptions;
    private readonly IHostEnvironment _environment;

    public AuthController(
        IAuthService authService,
        IOptions<JwtOptions> jwtOptions,
        IHostEnvironment environment)
    {
        _authService = authService;
        _jwtOptions = jwtOptions.Value;
        _environment = environment;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var session = await _authService.LoginAsync(request, cancellationToken);
        SetRefreshTokenCookie(session.RefreshToken, session.RefreshTokenExpiresAtUtc);
        return Ok(session.Response);
    }

    [AllowAnonymous]
    [HttpPost("register")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<AuthResponse>> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var session = await _authService.RegisterAsync(request, cancellationToken);
        SetRefreshTokenCookie(session.RefreshToken, session.RefreshTokenExpiresAtUtc);
        return StatusCode(StatusCodes.Status201Created, session.Response);
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken cancellationToken)
    {
        var rawToken = Request.Cookies[_jwtOptions.RefreshCookieName];
        var session = await _authService.RefreshAsync(rawToken, cancellationToken);
        SetRefreshTokenCookie(session.RefreshToken, session.RefreshTokenExpiresAtUtc);
        return Ok(session.Response);
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var rawToken = Request.Cookies[_jwtOptions.RefreshCookieName];
        await _authService.LogoutAsync(rawToken, cancellationToken);
        ClearRefreshTokenCookie();
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CurrentUserDto>> Me(CancellationToken cancellationToken)
    {
        var user = await _authService.GetCurrentUserAsync(cancellationToken);
        return Ok(user);
    }

    private void SetRefreshTokenCookie(string rawToken, DateTime expiresAtUtc)
    {
        Response.Cookies.Append(_jwtOptions.RefreshCookieName, rawToken, BuildCookieOptions(expiresAtUtc));
    }

    private void ClearRefreshTokenCookie()
    {
        Response.Cookies.Delete(_jwtOptions.RefreshCookieName, BuildCookieOptions(DateTime.UtcNow.AddDays(-1)));
    }

    private CookieOptions BuildCookieOptions(DateTime expiresAtUtc) => new()
    {
        HttpOnly = true,
        Secure = _jwtOptions.CrossSiteCookie || (_jwtOptions.RequireHttpsCookie && !_environment.IsDevelopment()),
        SameSite = _jwtOptions.CrossSiteCookie ? SameSiteMode.None : SameSiteMode.Lax,
        Expires = expiresAtUtc,
        Path = "/api/auth"
    };
}
