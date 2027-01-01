using System.Collections.Concurrent;
using System.Security.Claims;
using Relay.Application.Abstractions;
using Relay.Domain.Enums;
using Relay.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Relay.Api.Hubs;

public sealed record PresenceUserDto(Guid UserId, string FullName, string Role);

[Authorize]
public sealed class TicketsHub : Hub
{
    // In-memory presence tracking keyed by ticketId -> (connectionId -> user info).
    private static readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, PresenceUserDto>> TicketPresence = new();
    private static readonly ConcurrentDictionary<string, HashSet<Guid>> ConnectionTickets = new();

    private readonly IApplicationDbContext _db;
    private readonly ILogger<TicketsHub> _logger;

    public TicketsHub(IApplicationDbContext db, ILogger<TicketsHub> logger)
    {
        _db = db;
        _logger = logger;
    }

    public static string OrgGroup(Guid organizationId) => $"org:{organizationId:D}";
    public static string TicketGroup(Guid ticketId) => $"ticket:{ticketId:D}";
    public static string TicketStaffGroup(Guid ticketId) => $"ticket:{ticketId:D}:staff";

    public override async Task OnConnectedAsync()
    {
        var orgId = GetClaimGuid(RelayClaimTypes.OrganizationId);
        if (!orgId.HasValue)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, OrgGroup(orgId.Value));
        ConnectionTickets[Context.ConnectionId] = [];
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (ConnectionTickets.TryRemove(Context.ConnectionId, out var tickets))
        {
            foreach (var ticketId in tickets)
            {
                await RemovePresenceAndBroadcastAsync(ticketId);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinTicket(Guid ticketId)
    {
        var userId = GetClaimGuid(ClaimTypes.NameIdentifier) ?? GetClaimGuid("sub");
        var orgId = GetClaimGuid(RelayClaimTypes.OrganizationId);
        var role = GetRole();

        if (!userId.HasValue || !orgId.HasValue || !role.HasValue)
            throw new HubException("Authentication required.");

        var ticket = await _db.Tickets
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.Id == ticketId && !t.IsDeleted && t.OrganizationId == orgId.Value)
            .Select(t => new { t.Id, t.RequesterId })
            .FirstOrDefaultAsync();

        if (ticket is null)
            throw new HubException("Ticket not found in your organization.");

        if (role == UserRole.Customer && ticket.RequesterId != userId.Value)
            throw new HubException("Access denied.");

        await Groups.AddToGroupAsync(Context.ConnectionId, TicketGroup(ticketId));

        if (role is UserRole.Agent or UserRole.Admin)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, TicketStaffGroup(ticketId));
        }

        var fullName = Context.User?.FindFirstValue("name") ?? Context.User?.FindFirstValue(ClaimTypes.Name) ?? "User";
        var presenceMap = TicketPresence.GetOrAdd(ticketId, _ => new ConcurrentDictionary<string, PresenceUserDto>());
        presenceMap[Context.ConnectionId] = new PresenceUserDto(userId.Value, fullName, role.Value.ToString());

        if (ConnectionTickets.TryGetValue(Context.ConnectionId, out var joined))
        {
            lock (joined) { joined.Add(ticketId); }
        }

        await BroadcastPresenceAsync(ticketId);
        _logger.LogDebug("User {UserId} joined ticket room {TicketId}", userId, ticketId);
    }

    public async Task LeaveTicket(Guid ticketId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, TicketGroup(ticketId));
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, TicketStaffGroup(ticketId));

        if (ConnectionTickets.TryGetValue(Context.ConnectionId, out var joined))
        {
            lock (joined) { joined.Remove(ticketId); }
        }

        await RemovePresenceAndBroadcastAsync(ticketId);
    }

    public async Task SendTyping(Guid ticketId, bool isTyping)
    {
        var userId = GetClaimGuid(ClaimTypes.NameIdentifier) ?? GetClaimGuid("sub");
        if (!userId.HasValue) return;

        if (!TicketPresence.TryGetValue(ticketId, out var presence) || !presence.ContainsKey(Context.ConnectionId))
            return;

        var fullName = Context.User?.FindFirstValue("name") ?? Context.User?.FindFirstValue(ClaimTypes.Name) ?? "Someone";
        await Clients.OthersInGroup(TicketGroup(ticketId)).SendAsync("UserTyping", new
        {
            ticketId,
            userId = userId.Value,
            fullName,
            isTyping
        });
    }

    private async Task RemovePresenceAndBroadcastAsync(Guid ticketId)
    {
        if (TicketPresence.TryGetValue(ticketId, out var presenceMap))
        {
            presenceMap.TryRemove(Context.ConnectionId, out _);
            if (presenceMap.IsEmpty)
            {
                TicketPresence.TryRemove(ticketId, out _);
            }
        }

        await BroadcastPresenceAsync(ticketId);
    }

    private Task BroadcastPresenceAsync(Guid ticketId)
    {
        var viewers = TicketPresence.TryGetValue(ticketId, out var map)
            ? map.Values.DistinctBy(u => u.UserId).ToList()
            : new List<PresenceUserDto>();

        return Clients.Group(TicketGroup(ticketId)).SendAsync("PresenceUpdated", new
        {
            ticketId,
            viewers
        });
    }

    private Guid? GetClaimGuid(string claimType)
    {
        var raw = Context.User?.FindFirstValue(claimType);
        return Guid.TryParse(raw, out var id) ? id : null;
    }

    private UserRole? GetRole()
    {
        var raw = Context.User?.FindFirstValue("role") ?? Context.User?.FindFirstValue(ClaimTypes.Role);
        return Enum.TryParse<UserRole>(raw, ignoreCase: true, out var role) ? role : null;
    }
}
