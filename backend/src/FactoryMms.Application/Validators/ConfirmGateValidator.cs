using System;
using System.Linq;
using FactoryMms.Application.DTOs.Gate;
using FluentValidation;

namespace FactoryMms.Application.Validators;

public class ConfirmGateValidator : AbstractValidator<ConfirmGateDto>
{
    public ConfirmGateValidator()
    {
        RuleFor(x => x.RequestNo)
            .NotEmpty().WithMessage("Request number is required.")
            .MaximumLength(50).WithMessage("Request number cannot exceed 50 characters.");

        RuleFor(x => x.RowVersion)
            .GreaterThanOrEqualTo(0).WithMessage("Valid row version is required.");

        RuleFor(x => x.ScanMethod)
            .NotEmpty().WithMessage("Scan method is required.")
            .Must(m => m.Equals("QR", StringComparison.OrdinalIgnoreCase) || m.Equals("MANUAL", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Scan method must be either 'QR' or 'MANUAL'.");

        RuleFor(x => x.Remarks)
            .MaximumLength(500).WithMessage("Remarks cannot exceed 500 characters.");

        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("At least one item must be submitted for confirmation.")
            .Must(items => items.Any(i => i.ConfirmedQuantity > 0))
            .WithMessage("At least one item must have a confirmed quantity greater than zero.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.RequestItemId)
                .NotEmpty().WithMessage("Request item ID is required.");

            item.RuleFor(i => i.ConfirmedQuantity)
                .GreaterThanOrEqualTo(0m).WithMessage("Confirmed quantity cannot be negative.")
                .Must(HaveAtMostThreeDecimals).WithMessage("Confirmed quantity cannot have more than 3 decimal places.");
        });
    }

    private static bool HaveAtMostThreeDecimals(decimal value)
    {
        return decimal.Round(value, 3) == value;
    }
}
