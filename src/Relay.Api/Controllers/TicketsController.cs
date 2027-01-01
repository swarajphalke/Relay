using Relay.Application.DTOs.Tickets;
using Relay.Application.Services;
using Relay.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Relay.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/tickets")]
public sealed class TicketsController : ControllerBase
{
    private readonly ITicketService _ticketService;
    private readonly IAttachmentService _attachmentService;

    public TicketsController(ITicketService ticketService, IAttachmentService attachmentService)
    {
        _ticketService = ticketService;
        _attachmentService = attachmentService;
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<TicketListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<TicketListItemDto>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] TicketStatus? status,
        [FromQuery] TicketPriority? priority,
        [FromQuery] string? assignee,
        [FromQuery] string? slaState,
        [FromQuery] string? sortBy = "updatedAt",
        [FromQuery] string? sortDir = "desc",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new TicketQuery(search, status, priority, assignee, slaState, sortBy, sortDir, page, pageSize);
        return Ok(await _ticketService.GetTicketsAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TicketDetailDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TicketDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _ticketService.GetByIdAsync(id, cancellationToken));
    }

    [HttpPost]
    [ProducesResponseType<TicketDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TicketDetailDto>> Create(
        [FromBody] CreateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _ticketService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPatch("{id:guid}")]
    [ProducesResponseType<TicketDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TicketDetailDto>> Update(
        Guid id,
        [FromBody] UpdateTicketRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _ticketService.UpdateAsync(id, request, cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _ticketService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/comments")]
    [ProducesResponseType<CursorPageResult<TicketCommentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CursorPageResult<TicketCommentDto>>> GetComments(
        Guid id,
        [FromQuery] string? cursor,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _ticketService.GetCommentsAsync(id, cursor, limit, cancellationToken));
    }

    [HttpPost("{id:guid}/comments")]
    [ProducesResponseType<TicketCommentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TicketCommentDto>> AddComment(
        Guid id,
        [FromBody] CreateCommentRequest request,
        CancellationToken cancellationToken)
    {
        var comment = await _ticketService.AddCommentAsync(id, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, comment);
    }

    [HttpPost("{id:guid}/attachments")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [ProducesResponseType<TicketAttachmentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<TicketAttachmentDto>> UploadAttachment(
        Guid id,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new ProblemDetails { Title = "No file uploaded.", Status = 400 });

        await using var stream = file.OpenReadStream();
        var dto = await _attachmentService.UploadAsync(
            id,
            file.FileName,
            file.ContentType,
            file.Length,
            stream,
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, dto);
    }

    [HttpGet("{id:guid}/attachments/{attachmentId:guid}/download")]
    public async Task<IActionResult> DownloadAttachment(
        Guid id,
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        var (stream, contentType, fileName) = await _attachmentService.DownloadAsync(id, attachmentId, cancellationToken);
        return File(stream, contentType, fileName);
    }
}
