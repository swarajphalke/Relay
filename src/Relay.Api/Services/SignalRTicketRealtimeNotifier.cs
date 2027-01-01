using Relay.Api.Hubs;
using Relay.Application.Abstractions;
using Relay.Application.DTOs.Tickets;
using Microsoft.AspNetCore.SignalR;

namespace Relay.Api.Services;

public sealed class SignalRTicketRealtimeNotifier : ITicketRealtimeNotifier
{
    private readonly IHubContext<TicketsHub> _hubContext;

    public SignalRTicketRealtimeNotifier(IHubContext<TicketsHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task NotifyTicketCreatedAsync(Guid organizationId, TicketListItemDto ticket, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(TicketsHub.OrgGroup(organizationId))
            .SendAsync("TicketCreated", ticket, cancellationToken);

    public async Task NotifyTicketUpdatedAsync(Guid organizationId, TicketDetailDto ticket, CancellationToken cancellationToken = default)
    {
        await _hubContext.Clients.Group(TicketsHub.OrgGroup(organizationId))
            .SendAsync("TicketSummaryUpdated", new
            {
                ticket.Id,
                ticket.TicketNumber,
                ticket.Status,
                ticket.Priority,
                ticket.Assignee,
                ticket.IsSlaBreached,
                ticket.SlaHealth,
                ticket.UpdatedAtUtc,
                ticket.RowVersion
            }, cancellationToken);

        await _hubContext.Clients.Group(TicketsHub.TicketGroup(ticket.Id))
            .SendAsync("TicketUpdated", ticket, cancellationToken);
    }

    public Task NotifyCommentAddedAsync(Guid organizationId, Guid ticketId, TicketCommentDto comment, CancellationToken cancellationToken = default)
    {
        // Internal notes are only broadcast to the staff-only room so Customers never receive them over WebSockets.
        var targetGroup = comment.IsInternalNote
            ? TicketsHub.TicketStaffGroup(ticketId)
            : TicketsHub.TicketGroup(ticketId);

        return _hubContext.Clients.Group(targetGroup)
            .SendAsync("CommentAdded", comment, cancellationToken);
    }

    public Task NotifyAttachmentAddedAsync(Guid organizationId, Guid ticketId, TicketAttachmentDto attachment, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(TicketsHub.TicketGroup(ticketId))
            .SendAsync("AttachmentAdded", attachment, cancellationToken);

    public Task NotifySlaBreachedAsync(
        Guid organizationId,
        Guid ticketId,
        string ticketNumber,
        string title,
        string priority,
        DateTime breachedAtUtc,
        CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(TicketsHub.OrgGroup(organizationId))
            .SendAsync("SlaBreached", new
            {
                ticketId,
                ticketNumber,
                title,
                priority,
                breachedAtUtc
            }, cancellationToken);
}
