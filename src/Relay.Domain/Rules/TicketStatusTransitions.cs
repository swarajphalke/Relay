using Relay.Domain.Common;
using Relay.Domain.Enums;

namespace Relay.Domain.Rules;

public static class TicketStatusTransitions
{
    private static readonly IReadOnlyDictionary<TicketStatus, IReadOnlySet<TicketStatus>> Allowed =
        new Dictionary<TicketStatus, IReadOnlySet<TicketStatus>>
        {
            [TicketStatus.Open] = new HashSet<TicketStatus>
            {
                TicketStatus.InProgress,
                TicketStatus.Waiting,
                TicketStatus.Resolved,
                TicketStatus.Closed
            },
            [TicketStatus.InProgress] = new HashSet<TicketStatus>
            {
                TicketStatus.Open,
                TicketStatus.Waiting,
                TicketStatus.Resolved,
                TicketStatus.Closed
            },
            [TicketStatus.Waiting] = new HashSet<TicketStatus>
            {
                TicketStatus.Open,
                TicketStatus.InProgress,
                TicketStatus.Resolved,
                TicketStatus.Closed
            },
            [TicketStatus.Resolved] = new HashSet<TicketStatus>
            {
                TicketStatus.Open,
                TicketStatus.InProgress,
                TicketStatus.Closed
            },
            [TicketStatus.Closed] = new HashSet<TicketStatus>
            {
                TicketStatus.Open
            }
        };

    public static bool CanTransition(TicketStatus current, TicketStatus next)
    {
        if (current == next)
            return true;

        return Allowed.TryGetValue(current, out var targets) && targets.Contains(next);
    }

    public static IReadOnlyCollection<TicketStatus> GetAllowedTransitions(TicketStatus current) =>
        Allowed.TryGetValue(current, out var targets)
            ? targets.ToArray()
            : Array.Empty<TicketStatus>();

    public static void EnsureValid(TicketStatus current, TicketStatus next)
    {
        if (!CanTransition(current, next))
        {
            throw new DomainException(
                $"Cannot transition ticket from '{current}' to '{next}'.",
                code: "invalid_status_transition");
        }
    }
}
