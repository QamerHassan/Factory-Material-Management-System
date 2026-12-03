using FactoryMms.Application.DTOs.ProductionOrders;
using FluentValidation;

namespace FactoryMms.Application.Validators;

public class CreateProductionOrderValidator : AbstractValidator<CreateProductionOrderDto>
{
    public CreateProductionOrderValidator()
    {
        RuleFor(x => x.RecipeId)
            .NotEmpty().WithMessage("Recipe ID is required.");

        RuleFor(x => x.PlannedOutputQuantity)
            .GreaterThan(0).WithMessage("Planned output quantity must be greater than zero.");

        RuleFor(x => x.PlannedDate)
            .NotEmpty().WithMessage("Planned date is required.");

        RuleFor(x => x.Remarks)
            .MaximumLength(1000).WithMessage("Remarks cannot exceed 1000 characters.");
    }
}

public class RejectOrderValidator : AbstractValidator<RejectOrderDto>
{
    public RejectOrderValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Rejection reason is required.")
            .MinimumLength(3).WithMessage("Rejection reason must be at least 3 characters.")
            .MaximumLength(500).WithMessage("Rejection reason cannot exceed 500 characters.");
    }
}
