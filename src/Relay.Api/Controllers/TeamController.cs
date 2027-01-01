using Relay.Application.DTOs.Users;
using Relay.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Relay.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/team")]
public sealed class TeamController : ControllerBase
{
    private readonly ITeamService _teamService;

    public TeamController(ITeamService teamService)
    {
        _teamService = teamService;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TeamMemberDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeamMemberDto>>> GetMembers(
        [FromQuery] bool agentsOnly = false,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _teamService.GetMembersAsync(agentsOnly, cancellationToken));
    }

    [HttpPost("invite")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<TeamMemberDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TeamMemberDto>> Invite(
        [FromBody] InviteUserRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _teamService.InviteAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPatch("{userId:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<TeamMemberDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TeamMemberDto>> Update(
        Guid userId,
        [FromBody] UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _teamService.UpdateAsync(userId, request, cancellationToken));
    }
}
