using System.Collections.Generic;
using FactoryMms.Application.DTOs.Requests;
using FluentValidation;

namespace FactoryMms.Application.Validators;

public class CreateRequestDtoValidator : AbstractValidator<CreateRequestDto>
{
    public CreateRequestDtoValidator()
    {
        RuleFor(x => x.RequestType)
            .NotEmpty().WithMessage("Request type is required.")
            .Must(t => t == "IN" || t == "OUT").WithMessage("Request type must be 'IN' or 'OUT'.");

        RuleFor(x => x.Items)
            .NotNull()
            .Must(i => i.Count >= 0).WithMessage("Items must be a valid list.");

        RuleForEach(x => x.Items).SetValidator(new RequestItemInputDtoValidator());
    }
}

public class UpdateRequestDtoValidator : AbstractValidator<UpdateRequestDto>
{
    public UpdateRequestDtoValidator()
    {
        RuleFor(x => x.Items)
            .NotNull();

        RuleForEach(x => x.Items).SetValidator(new RequestItemInputDtoValidator());
    }
}

public class RequestItemInputDtoValidator : AbstractValidator<RequestItemInputDto>
{
    private const decimal MaxQty = 999_999.999m;

    public RequestItemInputDtoValidator()
    {
        RuleFor(x => x.MaterialId)
            .NotEmpty().WithMessage("Material ID is required.");

        RuleFor(x => x.RequestedQuantity)
            .GreaterThan(0).WithMessage("Requested quantity must be greater than zero.")
            .LessThanOrEqualTo(MaxQty).WithMessage($"Requested quantity cannot exceed {MaxQty}.")
            .Must(q => decimal.Round(q, 3) == q).WithMessage("Requested quantity supports at most 3 decimal places.");
    }
}

public class CancelRequestDtoValidator : AbstractValidator<CancelRequestDto>
{
    public CancelRequestDtoValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Cancellation reason is required.")
            .MaximumLength(500).WithMessage("Reason must not exceed 500 characters.");
    }
}
