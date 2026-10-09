using FactoryMms.Application.DTOs.MasterData;
using FluentValidation;

namespace FactoryMms.Application.Validators;

// --- Categories ---
public class CreateCategoryDtoValidator : AbstractValidator<CreateCategoryDto>
{
    public CreateCategoryDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Category name is required.")
            .MaximumLength(150).WithMessage("Category name must not exceed 150 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description must not exceed 500 characters.");
    }
}

public class UpdateCategoryDtoValidator : AbstractValidator<UpdateCategoryDto>
{
    public UpdateCategoryDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Category name is required.")
            .MaximumLength(150).WithMessage("Category name must not exceed 150 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description must not exceed 500 characters.");
    }
}

// --- Units ---
public class CreateUnitDtoValidator : AbstractValidator<CreateUnitDto>
{
    public CreateUnitDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Unit name is required.")
            .MaximumLength(100).WithMessage("Unit name must not exceed 100 characters.");

        RuleFor(x => x.Abbreviation)
            .NotEmpty().WithMessage("Unit abbreviation is required.")
            .MaximumLength(20).WithMessage("Unit abbreviation must not exceed 20 characters.");

        RuleFor(x => x.UnitType)
            .Must(t => string.IsNullOrEmpty(t) || t == "WEIGHT_VOLUME" || t == "COUNTED")
            .WithMessage("UnitType must be WEIGHT_VOLUME or COUNTED.");
    }
}

public class UpdateUnitDtoValidator : AbstractValidator<UpdateUnitDto>
{
    public UpdateUnitDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Unit name is required.")
            .MaximumLength(100).WithMessage("Unit name must not exceed 100 characters.");

        RuleFor(x => x.Abbreviation)
            .NotEmpty().WithMessage("Unit abbreviation is required.")
            .MaximumLength(20).WithMessage("Unit abbreviation must not exceed 20 characters.");

        RuleFor(x => x.UnitType)
            .Must(t => string.IsNullOrEmpty(t) || t == "WEIGHT_VOLUME" || t == "COUNTED")
            .WithMessage("UnitType must be WEIGHT_VOLUME or COUNTED.");
    }
}

// --- Materials ---
public class CreateMaterialDtoValidator : AbstractValidator<CreateMaterialDto>
{
    public CreateMaterialDtoValidator()
    {
        RuleFor(x => x.MaterialCode)
            .NotEmpty().WithMessage("Material code is required.")
            .MaximumLength(100).WithMessage("Material code must not exceed 100 characters.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Material name is required.")
            .MaximumLength(200).WithMessage("Material name must not exceed 200 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description must not exceed 500 characters.");

        RuleFor(x => x.CategoryId)
            .NotEmpty().WithMessage("Category ID is required.");

        RuleFor(x => x.UnitId)
            .NotEmpty().WithMessage("Unit ID is required.");

        RuleFor(x => x.MinimumStock)
            .GreaterThanOrEqualTo(0).WithMessage("Minimum stock must be greater than or equal to 0.");

        RuleFor(x => x.MaximumStock)
            .Must((dto, maxStock) => !maxStock.HasValue || maxStock.Value >= dto.MinimumStock)
            .WithMessage("Maximum stock must be greater than or equal to minimum stock.");
    }
}

public class UpdateMaterialDtoValidator : AbstractValidator<UpdateMaterialDto>
{
    public UpdateMaterialDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Material name is required.")
            .MaximumLength(200).WithMessage("Material name must not exceed 200 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description must not exceed 500 characters.");

        RuleFor(x => x.CategoryId)
            .NotEmpty().WithMessage("Category ID is required.");

        RuleFor(x => x.UnitId)
            .NotEmpty().WithMessage("Unit ID is required.");

        RuleFor(x => x.MinimumStock)
            .GreaterThanOrEqualTo(0).WithMessage("Minimum stock must be greater than or equal to 0.");

        RuleFor(x => x.MaximumStock)
            .Must((dto, maxStock) => !maxStock.HasValue || maxStock.Value >= dto.MinimumStock)
            .WithMessage("Maximum stock must be greater than or equal to minimum stock.");
    }
}

// --- Suppliers ---
public class CreateSupplierDtoValidator : AbstractValidator<CreateSupplierDto>
{
    public CreateSupplierDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Supplier name is required.")
            .MaximumLength(200).WithMessage("Supplier name must not exceed 200 characters.");

        RuleFor(x => x.ContactPerson)
            .MaximumLength(200).WithMessage("Contact person must not exceed 200 characters.");

        RuleFor(x => x.Phone)
            .MaximumLength(50).WithMessage("Phone number must not exceed 50 characters.");

        RuleFor(x => x.Email)
            .MaximumLength(255).WithMessage("Email must not exceed 255 characters.")
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Email format is invalid.");

        RuleFor(x => x.Address)
            .MaximumLength(500).WithMessage("Address must not exceed 500 characters.");
    }
}

public class UpdateSupplierDtoValidator : AbstractValidator<UpdateSupplierDto>
{
    public UpdateSupplierDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Supplier name is required.")
            .MaximumLength(200).WithMessage("Supplier name must not exceed 200 characters.");

        RuleFor(x => x.ContactPerson)
            .MaximumLength(200).WithMessage("Contact person must not exceed 200 characters.");

        RuleFor(x => x.Phone)
            .MaximumLength(50).WithMessage("Phone number must not exceed 50 characters.");

        RuleFor(x => x.Email)
            .MaximumLength(255).WithMessage("Email must not exceed 255 characters.")
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Email format is invalid.");

        RuleFor(x => x.Address)
            .MaximumLength(500).WithMessage("Address must not exceed 500 characters.");
    }
}

// --- Vehicles ---
public class CreateVehicleDtoValidator : AbstractValidator<CreateVehicleDto>
{
    public CreateVehicleDtoValidator()
    {
        RuleFor(x => x.VehicleNumber)
            .NotEmpty().WithMessage("Vehicle number is required.")
            .MaximumLength(100).WithMessage("Vehicle number must not exceed 100 characters.");

        RuleFor(x => x.VehicleType)
            .MaximumLength(100).WithMessage("Vehicle type must not exceed 100 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(255).WithMessage("Description must not exceed 255 characters.");
    }
}

public class UpdateVehicleDtoValidator : AbstractValidator<UpdateVehicleDto>
{
    public UpdateVehicleDtoValidator()
    {
        RuleFor(x => x.VehicleNumber)
            .NotEmpty().WithMessage("Vehicle number is required.")
            .MaximumLength(100).WithMessage("Vehicle number must not exceed 100 characters.");

        RuleFor(x => x.VehicleType)
            .MaximumLength(100).WithMessage("Vehicle type must not exceed 100 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(255).WithMessage("Description must not exceed 255 characters.");
    }
}

// --- Drivers ---
public class CreateDriverDtoValidator : AbstractValidator<CreateDriverDto>
{
    public CreateDriverDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Driver name is required.")
            .MaximumLength(200).WithMessage("Driver name must not exceed 200 characters.");

        RuleFor(x => x.Phone)
            .MaximumLength(50).WithMessage("Phone number must not exceed 50 characters.");

        RuleFor(x => x.LicenseNumber)
            .MaximumLength(100).WithMessage("License number must not exceed 100 characters.");
    }
}

public class UpdateDriverDtoValidator : AbstractValidator<UpdateDriverDto>
{
    public UpdateDriverDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Driver name is required.")
            .MaximumLength(200).WithMessage("Driver name must not exceed 200 characters.");

        RuleFor(x => x.Phone)
            .MaximumLength(50).WithMessage("Phone number must not exceed 50 characters.");

        RuleFor(x => x.LicenseNumber)
            .MaximumLength(100).WithMessage("License number must not exceed 100 characters.");
    }
}
