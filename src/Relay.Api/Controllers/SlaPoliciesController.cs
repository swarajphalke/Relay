using Relay.Application.DTOs.Sla;
using Relay.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Relay.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/sla-policies")]
public sealed class SlaPoliciesController : ControllerBase
{
    private readonly ISlaPolicyService _slaPolicyService;

    public SlaPoliciesController(ISlaPolicyService slaPolicyService)
    {
        _slaPolicyService = slaPolicyService;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SlaPolicyDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SlaPolicyDto>>> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await _slaPolicyService.GetPoliciesAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<SlaPolicyDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SlaPolicyDto>> Update(
        Guid id,
        [FromBody] UpdateSlaPolicyRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _slaPolicyService.UpdateAsync(id, request, cancellationToken));
    }
}
