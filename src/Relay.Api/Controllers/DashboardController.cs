using Relay.Application.DTOs.Dashboard;
using Relay.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Relay.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,Agent")]
[Route("api/dashboard")]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet("summary")]
    [ProducesResponseType<DashboardSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        return Ok(await _dashboardService.GetSummaryAsync(cancellationToken));
    }

    [HttpGet("email-outbox")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<IReadOnlyList<EmailOutboxItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EmailOutboxItemDto>>> GetEmailOutbox(
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _dashboardService.GetEmailOutboxAsync(limit, cancellationToken));
    }
}
