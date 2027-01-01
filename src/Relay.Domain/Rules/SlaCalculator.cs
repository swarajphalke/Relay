using Relay.Domain.Entities;
using Relay.Domain.Enums;

namespace Relay.Domain.Rules;

public enum SlaHealthState
{
    OnTrack = 0,
    AtRisk = 1,
    Breached = 2,
    Met = 3
}

public static class SlaCalculator
{
    public const int DefaultAtRiskThresholdMinutes = 30;

    public static (DateTime FirstResponseDueUtc, DateTime ResolutionDueUtc) CalculateDueDates(
        DateTime createdAtUtc,
        SlaPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);

        if (policy.FirstResponseMinutes <= 0)
            throw new ArgumentOutOfRangeException(nameof(policy), "FirstResponseMinutes must be positive.");
        if (policy.ResolutionMinutes < policy.FirstResponseMinutes)
            throw new ArgumentOutOfRangeException(nameof(policy), "ResolutionMinutes must be greater than or equal to FirstResponseMinutes.");

        var normalizedStart = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
        return (
            normalizedStart.AddMinutes(policy.FirstResponseMinutes),
            normalizedStart.AddMinutes(policy.ResolutionMinutes)
        );
    }

    public static bool IsBreached(Ticket ticket, DateTime utcNow)
    {
        if (ticket.IsSlaBreached)
            return true;

        var firstResponseBreached =
            ticket.FirstRespondedAtUtc is null &&
            ticket.Status is not (TicketStatus.Resolved or TicketStatus.Closed) &&
            utcNow > ticket.FirstResponseDueUtc;

        var resolutionBreached =
            ticket.ResolvedAtUtc is null &&
            ticket.Status is not (TicketStatus.Resolved or TicketStatus.Closed) &&
            utcNow > ticket.ResolutionDueUtc;

        return firstResponseBreached || resolutionBreached;
    }

    public static SlaHealthState EvaluateState(
        Ticket ticket,
        DateTime utcNow,
        int atRiskThresholdMinutes = DefaultAtRiskThresholdMinutes)
    {
        if (ticket.IsSlaBreached)
            return SlaHealthState.Breached;

        if (ticket.Status is TicketStatus.Resolved or TicketStatus.Closed)
            return SlaHealthState.Met;

        if (IsBreached(ticket, utcNow))
            return SlaHealthState.Breached;

        var nextDue = ticket.FirstRespondedAtUtc is null
            ? ticket.FirstResponseDueUtc
            : ticket.ResolutionDueUtc;

        return (nextDue - utcNow).TotalMinutes <= atRiskThresholdMinutes
            ? SlaHealthState.AtRisk
            : SlaHealthState.OnTrack;
    }

    public static IReadOnlyList<(TicketPriority Priority, string Name, int FirstResponseMinutes, int ResolutionMinutes)> GetDefaultPolicies() =>
    [
        (TicketPriority.Low, "Low Priority SLA", 240, 2880),         // 4h FR, 48h Resolution
        (TicketPriority.Medium, "Standard SLA", 120, 1440),          // 2h FR, 24h Resolution
        (TicketPriority.High, "High Priority SLA", 45, 480),         // 45m FR, 8h Resolution
        (TicketPriority.Critical, "Critical Incident SLA", 15, 180)  // 15m FR, 3h Resolution
    ];
}
