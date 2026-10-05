using FactoryMms.Application.DTOs.Approvals;
using FluentValidation;

namespace FactoryMms.Application.Validators;

public class SubmitApprovalDtoValidator : AbstractValidator<SubmitApprovalDto>
{
    public SubmitApprovalDtoValidator()
    {
        RuleFor(x => x.Action)
            .NotEmpty().WithMessage("Action is required.")
            .Must(a => !string.IsNullOrEmpty(a) && (a.ToUpperInvariant() == "APPROVED" || a.ToUpperInvariant() == "REJECTED"))
            .WithMessage("Action must be either 'APPROVED' or 'REJECTED'.");

        When(x => !string.IsNullOrEmpty(x.Action) && x.Action.ToUpperInvariant() == "REJECTED", () =>
        {
            RuleFor(x => x.Remarks)
                .NotEmpty().WithMessage("Remarks are required when rejecting an approval.")
                .MinimumLength(5).WithMessage("Remarks must be at least 5 characters.");
        });

        RuleFor(x => x.RowVersion)
            .GreaterThanOrEqualTo(0).WithMessage("Valid row version is required.");
    }
}
