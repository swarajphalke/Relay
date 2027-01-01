using Relay.Application.DTOs.Tickets;

namespace Relay.Application.Abstractions;

public interface ITicketRealtimeNotifier
{
    Task NotifyTicketCreatedAsync(Guid organizationId, TicketListItemDto ticket, CancellationToken cancellationToken = default);
    Task NotifyTicketUpdatedAsync(Guid organizationId, TicketDetailDto ticket, CancellationToken cancellationToken = default);
    Task NotifyCommentAddedAsync(Guid organizationId, Guid ticketId, TicketCommentDto comment, CancellationToken cancellationToken = default);
    Task NotifyAttachmentAddedAsync(Guid organizationId, Guid ticketId, TicketAttachmentDto attachment, CancellationToken cancellationToken = default);
    Task NotifySlaBreachedAsync(Guid organizationId, Guid ticketId, string ticketNumber, string title, string priority, DateTime breachedAtUtc, CancellationToken cancellationToken = default);
}
