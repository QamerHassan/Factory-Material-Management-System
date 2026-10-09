using FactoryMms.Application.DTOs.Recipes;
using FluentValidation;

namespace FactoryMms.Application.Validators;

public class CreateRecipeDtoValidator : AbstractValidator<CreateRecipeDto>
{
    public CreateRecipeDtoValidator()
    {
        RuleFor(x => x.ProductId)
            .NotEmpty().WithMessage("Product ID is required.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Recipe name is required.")
            .MaximumLength(200).WithMessage("Recipe name must not exceed 200 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(1000).WithMessage("Description must not exceed 1000 characters.");

        RuleFor(x => x.OutputQuantity)
            .GreaterThan(0).WithMessage("Output quantity must be greater than zero.");

        RuleFor(x => x.OutputUnitId)
            .NotEmpty().WithMessage("Output unit ID is required.");

        RuleFor(x => x.ExpectedYield)
            .GreaterThan(0).WithMessage("Expected yield must be greater than zero.");

        RuleFor(x => x.Lines)
            .NotEmpty().WithMessage("Recipe must contain at least one ingredient line.");

        RuleForEach(x => x.Lines).SetValidator(new CreateRecipeLineDtoValidator());
    }
}

public class UpdateRecipeDtoValidator : AbstractValidator<UpdateRecipeDto>
{
    public UpdateRecipeDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Recipe name is required.")
            .MaximumLength(200).WithMessage("Recipe name must not exceed 200 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(1000).WithMessage("Description must not exceed 1000 characters.");

        RuleFor(x => x.OutputQuantity)
            .GreaterThan(0).WithMessage("Output quantity must be greater than zero.");

        RuleFor(x => x.OutputUnitId)
            .NotEmpty().WithMessage("Output unit ID is required.");

        RuleFor(x => x.ExpectedYield)
            .GreaterThan(0).WithMessage("Expected yield must be greater than zero.");

        RuleFor(x => x.Lines)
            .NotEmpty().WithMessage("Recipe must contain at least one ingredient line.");

        RuleForEach(x => x.Lines).SetValidator(new CreateRecipeLineDtoValidator());
    }
}

public class CreateRecipeLineDtoValidator : AbstractValidator<CreateRecipeLineDto>
{
    public CreateRecipeLineDtoValidator()
    {
        RuleFor(x => x.MaterialId)
            .NotEmpty().WithMessage("Ingredient material ID is required.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Quantity must be greater than zero.");

        RuleFor(x => x.UnitId)
            .NotEmpty().WithMessage("Unit ID is required.");

        RuleFor(x => x.AllowedWastagePercentage)
            .InclusiveBetween(0, 100).WithMessage("Allowed wastage percentage must be between 0% and 100%.");

        RuleFor(x => x.Notes)
            .MaximumLength(500).WithMessage("Notes must not exceed 500 characters.");
    }
}
