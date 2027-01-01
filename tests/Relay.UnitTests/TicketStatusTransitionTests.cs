using Relay.Domain.Common;
using Relay.Domain.Entities;
using Relay.Domain.Enums;
using Relay.Domain.Rules;

namespace Relay.UnitTests;

public sealed class TicketStatusTransitionTests
{
    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.Open, TicketStatus.Resolved, true)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Waiting, true)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Closed, true)]
    [InlineData(TicketStatus.Closed, TicketStatus.Open, true)]
    [InlineData(TicketStatus.Closed, TicketStatus.InProgress, false)]
    [InlineData(TicketStatus.Closed, TicketStatus.Waiting, false)]
    [InlineData(TicketStatus.Closed, TicketStatus.Resolved, false)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Waiting, false)]
    public void CanTransition_EnforcesDomainMatrix(TicketStatus current, TicketStatus next, bool expected)
    {
        Assert.Equal(expected, TicketStatusTransitions.CanTransition(current, next));
    }

    [Fact]
    public void TransitionStatus_FromClosedToResolved_ThrowsDomainException()
    {
        var ticket = new Ticket { Status = TicketStatus.Closed };

        var ex = Assert.Throws<DomainException>(() =>
            ticket.TransitionStatus(TicketStatus.Resolved, DateTime.UtcNow));

        Assert.Equal("invalid_status_transition", ex.Code);
    }

    [Fact]
    public void TransitionStatus_ReopeningResolvedTicket_ClearsResolvedTimestamp()
    {
        var now = DateTime.UtcNow;
        var ticket = new Ticket
        {
            Status = TicketStatus.Resolved,
            ResolvedAtUtc = now.AddHours(-1)
        };

        ticket.TransitionStatus(TicketStatus.Open, now);

        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Null(ticket.ResolvedAtUtc);
        Assert.Null(ticket.ClosedAtUtc);
    }
}
