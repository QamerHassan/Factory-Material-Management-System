using System;
using FactoryMms.Application.DTOs.Inventory;
using FluentValidation;

namespace FactoryMms.Application.Validators;

public class StockFilterParamsValidator : AbstractValidator<StockFilterParams>
{
    private static readonly string[] AllowedStatuses = { "OUT_OF_STOCK", "LOW", "OVERSTOCK", "OK" };

    public StockFilterParamsValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1).WithMessage("Page must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100).WithMessage("PageSize must be between 1 and 100.");

        RuleFor(x => x.Status)
            .Must(s => string.IsNullOrEmpty(s) || Array.Exists(AllowedStatuses, a => a.Equals(s, StringComparison.OrdinalIgnoreCase)))
            .WithMessage("Status must be one of: OUT_OF_STOCK, LOW, OVERSTOCK, OK.");
    }
}

public class MaterialLedgerParamsValidator : AbstractValidator<MaterialLedgerParams>
{
    private static readonly string[] AllowedTypes = { "IN", "OUT", "ADJUSTMENT" };

    public MaterialLedgerParamsValidator()
    {
        RuleFor(x => x)
            .Must(x => !x.From.HasValue || !x.To.HasValue || x.From.Value <= x.To.Value)
            .WithMessage("'From' date must be less than or equal to 'To' date.");

        RuleFor(x => x)
            .Must(x => !x.From.HasValue || !x.To.HasValue || (x.To.Value - x.From.Value).TotalDays <= 366)
            .WithMessage("Date range cannot exceed 366 days.");

        RuleFor(x => x.Type)
            .Must(t => string.IsNullOrEmpty(t) || Array.Exists(AllowedTypes, a => a.Equals(t, StringComparison.OrdinalIgnoreCase)))
            .WithMessage("Type must be one of: IN, OUT, ADJUSTMENT.");
    }
}

public class GlobalTransactionFilterParamsValidator : AbstractValidator<GlobalTransactionFilterParams>
{
    private static readonly string[] AllowedTypes = { "IN", "OUT", "ADJUSTMENT" };

    public GlobalTransactionFilterParamsValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1).WithMessage("Page must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100).WithMessage("PageSize must be between 1 and 100.");

        RuleFor(x => x)
            .Must(x => !x.From.HasValue || !x.To.HasValue || x.From.Value <= x.To.Value)
            .WithMessage("'From' date must be less than or equal to 'To' date.");

        RuleFor(x => x)
            .Must(x => !x.From.HasValue || !x.To.HasValue || (x.To.Value - x.From.Value).TotalDays <= 366)
            .WithMessage("Date range cannot exceed 366 days.");

        RuleFor(x => x.Type)
            .Must(t => string.IsNullOrEmpty(t) || Array.Exists(AllowedTypes, a => a.Equals(t, StringComparison.OrdinalIgnoreCase)))
            .WithMessage("Type must be one of: IN, OUT, ADJUSTMENT.");
    }
}

public class CreateAdjustmentDtoValidator : AbstractValidator<CreateAdjustmentDto>
{
    private static readonly string[] AllowedTypes = { "IN", "OUT" };

    public CreateAdjustmentDtoValidator()
    {
        RuleFor(x => x.MaterialId)
            .NotEmpty().WithMessage("Material ID is required.");

        RuleFor(x => x.AdjustmentType)
            .NotEmpty().WithMessage("Adjustment type is required.")
            .Must(t => Array.Exists(AllowedTypes, a => a.Equals(t, StringComparison.OrdinalIgnoreCase)))
            .WithMessage("Adjustment type must be either 'IN' or 'OUT'.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Quantity must be greater than zero.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Reason is required.")
            .MaximumLength(500).WithMessage("Reason cannot exceed 500 characters.");
    }
}

public class DecideAdjustmentDtoValidator : AbstractValidator<DecideAdjustmentDto>
{
    private static readonly string[] AllowedActions = { "APPROVED", "REJECTED" };

    public DecideAdjustmentDtoValidator()
    {
        RuleFor(x => x.Action)
            .NotEmpty().WithMessage("Action is required.")
            .Must(a => Array.Exists(AllowedActions, x => x.Equals(a, StringComparison.OrdinalIgnoreCase)))
            .WithMessage("Action must be either 'APPROVED' or 'REJECTED'.");

        RuleFor(x => x.Remarks)
            .MaximumLength(500).WithMessage("Remarks cannot exceed 500 characters.");
    }
}

