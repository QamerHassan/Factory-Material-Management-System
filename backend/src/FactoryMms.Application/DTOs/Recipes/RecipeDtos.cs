using System;
using System.Collections.Generic;
using FactoryMms.Application.DTOs.Common;

namespace FactoryMms.Application.DTOs.Recipes;

public class RecipeDto
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string ProductCode { get; set; } = null!;
    public string ProductName { get; set; } = null!;
    public string ProductType { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public decimal OutputQuantity { get; set; }
    public Guid OutputUnitId { get; set; }
    public string OutputUnitName { get; set; } = null!;
    public string OutputUnitAbbreviation { get; set; } = null!;
    public decimal ExpectedYield { get; set; }
    public int Version { get; set; }
    public string Status { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<RecipeLineDto> Lines { get; set; } = new();
}

public class RecipeLineDto
{
    public Guid Id { get; set; }
    public Guid RecipeId { get; set; }
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = null!;
    public string MaterialName { get; set; } = null!;
    public string MaterialType { get; set; } = null!;
    public decimal Quantity { get; set; }
    public Guid UnitId { get; set; }
    public string UnitName { get; set; } = null!;
    public string UnitAbbreviation { get; set; } = null!;
    public decimal AllowedWastagePercentage { get; set; }
    public string? Notes { get; set; }
}

public class CreateRecipeDto
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public decimal OutputQuantity { get; set; }
    public Guid OutputUnitId { get; set; }
    public decimal ExpectedYield { get; set; } = 100m;
    public List<CreateRecipeLineDto> Lines { get; set; } = new();
}

public class UpdateRecipeDto
{
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public decimal OutputQuantity { get; set; }
    public Guid OutputUnitId { get; set; }
    public decimal ExpectedYield { get; set; } = 100m;
    public List<CreateRecipeLineDto> Lines { get; set; } = new();
}

public class CreateRecipeLineDto
{
    public Guid MaterialId { get; set; }
    public decimal Quantity { get; set; }
    public Guid UnitId { get; set; }
    public decimal AllowedWastagePercentage { get; set; } = 0m;
    public string? Notes { get; set; }
}

public class RecipeFilterParams : PaginationParams
{
    public Guid? ProductId { get; set; }
    public string? Status { get; set; }
}

public class RecipeScalingResultDto
{
    public Guid RecipeId { get; set; }
    public string RecipeName { get; set; } = null!;
    public Guid ProductId { get; set; }
    public string ProductCode { get; set; } = null!;
    public string ProductName { get; set; } = null!;
    public decimal BaseOutputQuantity { get; set; }
    public decimal TargetOutputQuantity { get; set; }
    public string OutputUnitAbbreviation { get; set; } = null!;
    public decimal ScaleFactor { get; set; }
    public List<RequiredIngredientDto> Ingredients { get; set; } = new();
    public bool HasShortage { get; set; }
}

public class RequiredIngredientDto
{
    public Guid MaterialId { get; set; }
    public string MaterialCode { get; set; } = null!;
    public string MaterialName { get; set; } = null!;
    public string MaterialType { get; set; } = null!;
    
    /// <summary>
    /// Base recipe line quantity scaled by scaleFactor (without wastage).
    /// </summary>
    public decimal ScaledQuantity { get; set; }
    
    /// <summary>
    /// Recipe unit abbreviation (e.g. "G" or "KG").
    /// </summary>
    public string RecipeUnitAbbreviation { get; set; } = null!;
    public Guid RecipeUnitId { get; set; }

    /// <summary>
    /// Allowed process wastage percentage (e.g. 5.0%).
    /// </summary>
    public decimal AllowedWastagePercentage { get; set; }

    /// <summary>
    /// Gross required quantity in recipe unit (ScaledQuantity * (1 + AllowedWastagePercentage / 100)).
    /// </summary>
    public decimal GrossRequiredInRecipeUnit { get; set; }

    /// <summary>
    /// Material's primary stock inventory unit.
    /// </summary>
    public Guid StockUnitId { get; set; }
    public string StockUnitAbbreviation { get; set; } = null!;

    /// <summary>
    /// Conversion factor applied: RecipeUnit * ConversionFactor = StockUnit.
    /// </summary>
    public decimal ConversionFactor { get; set; } = 1m;

    /// <summary>
    /// Total required in stock base unit.
    /// </summary>
    public decimal TotalRequiredInStockUnit { get; set; }

    /// <summary>
    /// Current non-expired AVAILABLE physical stock in stock base unit.
    /// </summary>
    public decimal AvailableNonExpiredStock { get; set; }

    /// <summary>
    /// Quantity missing if available stock is less than total required in stock unit (0 if in stock).
    /// </summary>
    public decimal ShortageQuantity { get; set; }

    /// <summary>
    /// True if available stock < total required in stock unit.
    /// </summary>
    public bool IsShort { get; set; }

    /// <summary>
    /// User-facing formatted warning message, e.g. "Short by 12.50 KG".
    /// </summary>
    public string? WarningMessage { get; set; }
}
