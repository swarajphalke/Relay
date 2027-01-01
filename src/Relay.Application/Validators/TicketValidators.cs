using Relay.Application.DTOs.Sla;
using Relay.Application.DTOs.Tickets;
using Relay.Application.DTOs.Users;
using FluentValidation;

namespace Relay.Application.Validators;

public sealed class CreateTicketRequestValidator : AbstractValidator<CreateTicketRequest>
{
    public CreateTicketRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Title is required.")
            .MinimumLength(4).WithMessage("Title must be at least 4 characters.")
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Description is required.")
            .MinimumLength(10).WithMessage("Description must be at least 10 characters.")
            .MaximumLength(4000);

        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class UpdateTicketRequestValidator : AbstractValidator<UpdateTicketRequest>
{
    public UpdateTicketRequestValidator()
    {
        RuleFor(x => x.RowVersion)
            .NotEmpty().WithMessage("RowVersion token is required for concurrency protection.");

        RuleFor(x => x.Title)
            .MinimumLength(4).MaximumLength(200)
            .When(x => x.Title is not null);

        RuleFor(x => x.Description)
            .MinimumLength(10).MaximumLength(4000)
            .When(x => x.Description is not null);

        RuleFor(x => x.Status).IsInEnum().When(x => x.Status.HasValue);
        RuleFor(x => x.Priority).IsInEnum().When(x => x.Priority.HasValue);
    }
}

public sealed class CreateCommentRequestValidator : AbstractValidator<CreateCommentRequest>
{
    public CreateCommentRequestValidator()
    {
        RuleFor(x => x.Body)
            .NotEmpty().WithMessage("Comment body cannot be empty.")
            .MaximumLength(4000);
    }
}

public sealed class UpdateSlaPolicyRequestValidator : AbstractValidator<UpdateSlaPolicyRequest>
{
    public UpdateSlaPolicyRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.FirstResponseMinutes)
            .InclusiveBetween(5, 10080)
            .WithMessage("First response target must be between 5 minutes and 7 days.");
        RuleFor(x => x.ResolutionMinutes)
            .InclusiveBetween(15, 43200)
            .WithMessage("Resolution target must be between 15 minutes and 30 days.")
            .GreaterThanOrEqualTo(x => x.FirstResponseMinutes)
            .WithMessage("Resolution target must be greater than or equal to first response target.");
    }
}

public sealed class InviteUserRequestValidator : AbstractValidator<InviteUserRequest>
{
    public InviteUserRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(120);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Role).IsInEnum();
        RuleFor(x => x.JobTitle).MaximumLength(100);
        RuleFor(x => x.TemporaryPassword)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(200);
    }
}
