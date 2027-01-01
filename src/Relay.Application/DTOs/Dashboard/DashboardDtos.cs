using Relay.Application.DTOs.Tickets;

namespace Relay.Application.DTOs.Dashboard;

public sealed record VolumePointDto(
    string Date,
    string Label,
    int Created,
    int Resolved);

public sealed record BreakdownItemDto(
    string Key,
    int Count);

public sealed record AgentWorkloadDto(
    Guid UserId,
    string FullName,
    string Role,
    int OpenCount,
    int ResolvedLast14Days,
    int BreachedOpenCount);

public sealed record DashboardSummaryDto(
    int OpenTickets,
    int UnassignedTickets,
    int AtRiskTickets,
    int BreachedTickets,
    int ResolvedLast7Days,
    double SlaCompliancePercent,
    double AvgFirstResponseMinutes,
    double AvgResolutionHours,
    IReadOnlyList<VolumePointDto> VolumeTrend,
    IReadOnlyList<BreakdownItemDto> ByStatus,
    IReadOnlyList<BreakdownItemDto> ByPriority,
    IReadOnlyList<AgentWorkloadDto> AgentWorkload,
    IReadOnlyList<TicketListItemDto> NeedsAttention,
    DateTime GeneratedAtUtc);

public sealed record EmailOutboxItemDto(
    Guid Id,
    string ToEmail,
    string Subject,
    string Body,
    string Status,
    int AttemptCount,
    DateTime? SentAtUtc,
    string? LastError,
    string? CorrelationType,
    DateTime CreatedAtUtc);
