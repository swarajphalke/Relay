using Relay.Application.DTOs.Auth;
using Relay.Application.DTOs.Sla;
using Relay.Application.DTOs.Tickets;
using Relay.Application.Validators;
using Relay.Domain.Enums;

namespace Relay.UnitTests;

public sealed class ValidatorTests
{
    [Fact]
    public void CreateTicketValidator_RejectsShortTitleAndDescription()
    {
        var validator = new CreateTicketRequestValidator();
        var result = validator.Validate(new CreateTicketRequest("Hi", "Too short", TicketPriority.Medium));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateTicketRequest.Title));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateTicketRequest.Description));
    }

    [Fact]
    public void UpdateTicketValidator_RequiresRowVersion()
    {
        var validator = new UpdateTicketRequestValidator();
        var result = validator.Validate(new UpdateTicketRequest("", Status: TicketStatus.InProgress));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateTicketRequest.RowVersion));
    }

    [Fact]
    public void UpdateSlaPolicyValidator_RejectsResolutionLessThanFirstResponse()
    {
        var validator = new UpdateSlaPolicyRequestValidator();
        var result = validator.Validate(new UpdateSlaPolicyRequest("Custom", 120, 60, true));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateSlaPolicyRequest.ResolutionMinutes));
    }

    [Fact]
    public void RegisterValidator_EnforcesPasswordComplexity()
    {
        var validator = new RegisterRequestValidator();
        var result = validator.Validate(new RegisterRequest("Acme", "Ananya Deshmukh", "ananya@acme.io", "lowercase"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(RegisterRequest.Password));
    }
}
