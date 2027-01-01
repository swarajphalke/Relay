using Relay.Domain.Entities;
using Relay.Domain.Enums;
using Relay.Domain.Rules;

namespace Relay.UnitTests;

public sealed class SlaCalculatorTests
{
    [Fact]
    public void CalculateDueDates_AddsConfiguredMinutesInUtc()
    {
        var created = new DateTime(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        var policy = new SlaPolicy
        {
            Priority = TicketPriority.Critical,
            FirstResponseMinutes = 15,
            ResolutionMinutes = 180
        };

        var (firstResponseDue, resolutionDue) = SlaCalculator.CalculateDueDates(created, policy);

        Assert.Equal(created.AddMinutes(15), firstResponseDue);
        Assert.Equal(created.AddMinutes(180), resolutionDue);
        Assert.Equal(DateTimeKind.Utc, firstResponseDue.Kind);
    }

    [Fact]
    public void CalculateDueDates_ThrowsWhenResolutionPrecedesFirstResponse()
    {
        var policy = new SlaPolicy
        {
            FirstResponseMinutes = 120,
            ResolutionMinutes = 60
        };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SlaCalculator.CalculateDueDates(DateTime.UtcNow, policy));
    }

    [Fact]
    public void EvaluateState_ReturnsAtRiskWhenUnderThreshold()
    {
        var now = DateTime.UtcNow;
        var ticket = new Ticket
        {
            Status = TicketStatus.Open,
            FirstResponseDueUtc = now.AddMinutes(20),
            ResolutionDueUtc = now.AddHours(4)
        };

        Assert.Equal(SlaHealthState.AtRisk, SlaCalculator.EvaluateState(ticket, now));
    }

    [Fact]
    public void EvaluateState_ReturnsBreachedWhenFirstResponseOverdue()
    {
        var now = DateTime.UtcNow;
        var ticket = new Ticket
        {
            Status = TicketStatus.InProgress,
            FirstResponseDueUtc = now.AddMinutes(-5),
            ResolutionDueUtc = now.AddHours(2),
            FirstRespondedAtUtc = null
        };

        Assert.True(SlaCalculator.IsBreached(ticket, now));
        Assert.Equal(SlaHealthState.Breached, SlaCalculator.EvaluateState(ticket, now));
    }

    [Fact]
    public void EvaluateState_ReturnsMetForResolvedNonBreachedTicket()
    {
        var now = DateTime.UtcNow;
        var ticket = new Ticket
        {
            Status = TicketStatus.Resolved,
            FirstResponseDueUtc = now.AddMinutes(-120),
            ResolutionDueUtc = now.AddMinutes(-60),
            FirstRespondedAtUtc = now.AddMinutes(-130),
            ResolvedAtUtc = now.AddMinutes(-70),
            IsSlaBreached = false
        };

        Assert.Equal(SlaHealthState.Met, SlaCalculator.EvaluateState(ticket, now));
    }
}
