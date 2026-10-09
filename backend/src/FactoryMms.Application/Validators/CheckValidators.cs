using System;
using FactoryMms.Application.DTOs.Checks;
using FluentValidation;

namespace FactoryMms.Application.Validators;

public class SubmitInspectionDtoValidator : AbstractValidator<SubmitInspectionDto>
{
    public SubmitInspectionDtoValidator()
    {
        RuleFor(x => x.Result)
            .NotEmpty().WithMessage("Inspection result is required.")
            .Must(r => string.Equals(r, "ACCEPTED", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(r, "REJECTED", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(r, "QUARANTINE", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Result must be 'ACCEPTED', 'REJECTED', or 'QUARANTINE'.");

        When(x => string.Equals(x.Result, "REJECTED", StringComparison.OrdinalIgnoreCase), () =>
        {
            RuleFor(x => x.Remarks)
                .NotEmpty().WithMessage("Remarks are required when rejecting an inspection.")
                .MinimumLength(5).WithMessage("Rejection remarks must be at least 5 characters.");
        });

        RuleForEach(x => x.Items).SetValidator(new CheckItemInputDtoValidator());
    }
}

public class CheckItemInputDtoValidator : AbstractValidator<CheckItemInputDto>
{
    public CheckItemInputDtoValidator()
    {
        RuleFor(x => x.RequestItemId)
            .NotEmpty().WithMessage("Request item ID is required.");

        When(x => x.ActualQuantity.HasValue, () =>
        {
            RuleFor(x => x.ActualQuantity!.Value)
                .GreaterThanOrEqualTo(0m).WithMessage("Actual quantity cannot be negative.")
                .Must(HaveAtMostThreeDecimals).WithMessage("Actual quantity cannot have more than 3 decimal places.");
        });
    }

    private static bool HaveAtMostThreeDecimals(decimal value)
    {
        return decimal.Round(value, 3) == value;
    }
}
