using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Recipes;
using FactoryMms.Application.Exceptions;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FactoryMms.Infrastructure.Services;

public class RecipeService : IRecipeService
{
    private readonly AppDbContext _dbContext;
    private readonly IAuditLogService _auditLogService;

    public RecipeService(AppDbContext dbContext, IAuditLogService auditLogService)
    {
        _dbContext = dbContext;
        _auditLogService = auditLogService;
    }

    private static RecipeDto MapToDto(Recipe r) => new()
    {
        Id = r.Id,
        ProductId = r.ProductId,
        ProductCode = r.Product?.MaterialCode ?? string.Empty,
        ProductName = r.Product?.Name ?? string.Empty,
        ProductType = r.Product?.MaterialType ?? string.Empty,
        Name = r.Name,
        Description = r.Description,
        OutputQuantity = r.OutputQuantity,
        OutputUnitId = r.OutputUnitId,
        OutputUnitName = r.OutputUnit?.Name ?? string.Empty,
        OutputUnitAbbreviation = r.OutputUnit?.Abbreviation ?? string.Empty,
        ExpectedYield = r.ExpectedYield,
        Version = r.Version,
        Status = r.Status,
        CreatedAt = r.CreatedAt,
        UpdatedAt = r.UpdatedAt,
        Lines = r.Lines.Select(l => new RecipeLineDto
        {
            Id = l.Id,
            RecipeId = l.RecipeId,
            MaterialId = l.MaterialId,
            MaterialCode = l.Material?.MaterialCode ?? string.Empty,
            MaterialName = l.Material?.Name ?? string.Empty,
            MaterialType = l.Material?.MaterialType ?? string.Empty,
            Quantity = l.Quantity,
            UnitId = l.UnitId,
            UnitName = l.Unit?.Name ?? string.Empty,
            UnitAbbreviation = l.Unit?.Abbreviation ?? string.Empty,
            AllowedWastagePercentage = l.AllowedWastagePercentage,
            Notes = l.Notes
        }).ToList()
    };

    public async Task<PagedResult<RecipeDto>> GetAllAsync(RecipeFilterParams filter)
    {
        var query = _dbContext.Recipes
            .AsNoTracking()
            .Include(r => r.Product)
            .Include(r => r.OutputUnit)
            .Include(r => r.Lines).ThenInclude(l => l.Material)
            .Include(r => r.Lines).ThenInclude(l => l.Unit)
            .AsQueryable();

        if (filter.ProductId.HasValue)
            query = query.Where(r => r.ProductId == filter.ProductId.Value);

        if (!string.IsNullOrWhiteSpace(filter.Status))
            query = query.Where(r => r.Status == filter.Status.ToUpper());

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim().ToLower();
            query = query.Where(r =>
                r.Name.ToLower().Contains(search) ||
                r.Product.Name.ToLower().Contains(search) ||
                r.Product.MaterialCode.ToLower().Contains(search));
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderBy(r => r.Product.Name)
            .ThenByDescending(r => r.Version)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        return new PagedResult<RecipeDto>(items.Select(MapToDto).ToList(), total, filter.Page, filter.PageSize);
    }

    public async Task<RecipeDto> GetByIdAsync(Guid id)
    {
        var recipe = await _dbContext.Recipes
            .AsNoTracking()
            .Include(r => r.Product)
            .Include(r => r.OutputUnit)
            .Include(r => r.Lines).ThenInclude(l => l.Material)
            .Include(r => r.Lines).ThenInclude(l => l.Unit)
            .FirstOrDefaultAsync(r => r.Id == id)
            ?? throw new NotFoundException($"Recipe with ID '{id}' was not found.");

        return MapToDto(recipe);
    }

    public async Task<RecipeDto?> GetActiveByProductAsync(Guid productId)
    {
        var recipe = await _dbContext.Recipes
            .AsNoTracking()
            .Include(r => r.Product)
            .Include(r => r.OutputUnit)
            .Include(r => r.Lines).ThenInclude(l => l.Material)
            .Include(r => r.Lines).ThenInclude(l => l.Unit)
            .FirstOrDefaultAsync(r => r.ProductId == productId && r.Status == "ACTIVE");

        return recipe != null ? MapToDto(recipe) : null;
    }

    public async Task<RecipeDto> CreateAsync(CreateRecipeDto dto, Guid? userId = null, string? ipAddress = null)
    {
        // 1. Validate Product
        var product = await _dbContext.Materials.FirstOrDefaultAsync(m => m.Id == dto.ProductId)
            ?? throw new NotFoundException($"Product with ID '{dto.ProductId}' not found.");

        if (product.MaterialType != "FINISHED_GOOD" && product.MaterialType != "SEMI_FINISHED")
        {
            throw new ValidationException(
                $"Recipe can only be created for FINISHED_GOOD or SEMI_FINISHED materials. Material '{product.Name}' is '{product.MaterialType}'.");
        }

        // Validate Output Unit
        if (!await _dbContext.Units.AnyAsync(u => u.Id == dto.OutputUnitId))
            throw new NotFoundException($"Output unit '{dto.OutputUnitId}' not found.");

        if (dto.Lines == null || dto.Lines.Count == 0)
            throw new ValidationException("Recipe must contain at least one ingredient line.");

        // 2. Validate Ingredient Lines
        var ingredientIds = dto.Lines.Select(l => l.MaterialId).Distinct().ToList();
        var materials = await _dbContext.Materials.Where(m => ingredientIds.Contains(m.Id)).ToListAsync();
        var materialMap = materials.ToDictionary(m => m.Id);

        foreach (var line in dto.Lines)
        {
            if (!materialMap.TryGetValue(line.MaterialId, out var ingMat))
                throw new NotFoundException($"Ingredient material with ID '{line.MaterialId}' not found.");

            if (ingMat.MaterialType != "RAW_MATERIAL" && ingMat.MaterialType != "PACKAGING" && ingMat.MaterialType != "SEMI_FINISHED")
            {
                throw new ValidationException(
                    $"Ingredient '{ingMat.Name}' has invalid type '{ingMat.MaterialType}'. Allowed types: RAW_MATERIAL, PACKAGING, SEMI_FINISHED.");
            }

            if (!await _dbContext.Units.AnyAsync(u => u.Id == line.UnitId))
                throw new NotFoundException($"Unit '{line.UnitId}' for ingredient '{ingMat.Name}' not found.");
        }

        // 3. Validate Circular Dependency
        await ValidateNoCircularDependencyAsync(dto.ProductId, ingredientIds);

        // 4. Calculate Version Number
        var currentMaxVersion = await _dbContext.Recipes
            .Where(r => r.ProductId == dto.ProductId)
            .MaxAsync(r => (int?)r.Version) ?? 0;

        var now = DateTime.UtcNow;
        var recipe = new Recipe
        {
            Id = Guid.NewGuid(),
            ProductId = dto.ProductId,
            Name = dto.Name.Trim(),
            Description = dto.Description?.Trim(),
            OutputQuantity = dto.OutputQuantity,
            OutputUnitId = dto.OutputUnitId,
            ExpectedYield = dto.ExpectedYield,
            Version = currentMaxVersion + 1,
            Status = "DRAFT",
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var line in dto.Lines)
        {
            recipe.Lines.Add(new RecipeLine
            {
                Id = Guid.NewGuid(),
                RecipeId = recipe.Id,
                MaterialId = line.MaterialId,
                Quantity = line.Quantity,
                UnitId = line.UnitId,
                AllowedWastagePercentage = line.AllowedWastagePercentage,
                Notes = line.Notes?.Trim()
            });
        }

        _dbContext.Recipes.Add(recipe);
        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync("CREATE", "Recipe", recipe.Id, null, new
        {
            recipe.ProductId,
            recipe.Name,
            recipe.Version,
            recipe.Status,
            LineCount = recipe.Lines.Count
        }, userId, ipAddress);

        return await GetByIdAsync(recipe.Id);
    }

    public async Task<RecipeDto> UpdateAsync(Guid id, UpdateRecipeDto dto, Guid? userId = null, string? ipAddress = null)
    {
        var recipe = await _dbContext.Recipes
            .Include(r => r.Lines)
            .Include(r => r.Product)
            .FirstOrDefaultAsync(r => r.Id == id)
            ?? throw new NotFoundException($"Recipe '{id}' not found.");

        if (recipe.Status == "RETIRED")
            throw new ValidationException("Cannot update a RETIRED recipe. Please create a new version.");

        // Validate Output Unit
        if (!await _dbContext.Units.AnyAsync(u => u.Id == dto.OutputUnitId))
            throw new NotFoundException($"Output unit '{dto.OutputUnitId}' not found.");

        if (dto.Lines == null || dto.Lines.Count == 0)
            throw new ValidationException("Recipe must contain at least one ingredient line.");

        // Validate Ingredients
        var ingredientIds = dto.Lines.Select(l => l.MaterialId).Distinct().ToList();
        var materials = await _dbContext.Materials.Where(m => ingredientIds.Contains(m.Id)).ToListAsync();
        var materialMap = materials.ToDictionary(m => m.Id);

        foreach (var line in dto.Lines)
        {
            if (!materialMap.TryGetValue(line.MaterialId, out var ingMat))
                throw new NotFoundException($"Ingredient material with ID '{line.MaterialId}' not found.");

            if (ingMat.MaterialType != "RAW_MATERIAL" && ingMat.MaterialType != "PACKAGING" && ingMat.MaterialType != "SEMI_FINISHED")
            {
                throw new ValidationException(
                    $"Ingredient '{ingMat.Name}' has invalid type '{ingMat.MaterialType}'. Allowed types: RAW_MATERIAL, PACKAGING, SEMI_FINISHED.");
            }

            if (!await _dbContext.Units.AnyAsync(u => u.Id == line.UnitId))
                throw new NotFoundException($"Unit '{line.UnitId}' for ingredient '{ingMat.Name}' not found.");
        }

        // Validate Circular Dependency
        await ValidateNoCircularDependencyAsync(recipe.ProductId, ingredientIds, recipe.Id);

        var now = DateTime.UtcNow;
        recipe.Name = dto.Name.Trim();
        recipe.Description = dto.Description?.Trim();
        recipe.OutputQuantity = dto.OutputQuantity;
        recipe.OutputUnitId = dto.OutputUnitId;
        recipe.ExpectedYield = dto.ExpectedYield;
        recipe.UpdatedAt = now;

        // Replace Lines
        _dbContext.RecipeLines.RemoveRange(recipe.Lines);
        recipe.Lines.Clear();

        foreach (var line in dto.Lines)
        {
            recipe.Lines.Add(new RecipeLine
            {
                Id = Guid.NewGuid(),
                RecipeId = recipe.Id,
                MaterialId = line.MaterialId,
                Quantity = line.Quantity,
                UnitId = line.UnitId,
                AllowedWastagePercentage = line.AllowedWastagePercentage,
                Notes = line.Notes?.Trim()
            });
        }

        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync("UPDATE", "Recipe", recipe.Id, null, new
        {
            recipe.Name,
            recipe.OutputQuantity,
            LineCount = recipe.Lines.Count
        }, userId, ipAddress);

        return await GetByIdAsync(recipe.Id);
    }

    public async Task<RecipeDto> ActivateAsync(Guid id, Guid? userId = null, string? ipAddress = null)
    {
        var recipe = await _dbContext.Recipes
            .Include(r => r.Product)
            .FirstOrDefaultAsync(r => r.Id == id)
            ?? throw new NotFoundException($"Recipe '{id}' not found.");

        if (recipe.Status == "ACTIVE")
            return await GetByIdAsync(id); // Already active

        if (recipe.Status == "RETIRED")
            throw new ValidationException("Cannot activate a RETIRED recipe. Please create a new version.");

        // Rule: Only one ACTIVE version per product
        var existingActive = await _dbContext.Recipes
            .FirstOrDefaultAsync(r => r.ProductId == recipe.ProductId && r.Status == "ACTIVE" && r.Id != recipe.Id);

        if (existingActive != null)
        {
            throw new ConflictException(
                $"Product '{recipe.Product.Name}' already has an ACTIVE recipe version (Version {existingActive.Version}). " +
                "Only one ACTIVE version is permitted. Retire the existing active version first.");
        }

        recipe.Status = "ACTIVE";
        recipe.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync("ACTIVATE", "Recipe", recipe.Id, null, new
        {
            recipe.ProductId,
            recipe.Version,
            Status = "ACTIVE"
        }, userId, ipAddress);

        return await GetByIdAsync(recipe.Id);
    }

    public async Task<RecipeDto> RetireAsync(Guid id, Guid? userId = null, string? ipAddress = null)
    {
        var recipe = await _dbContext.Recipes
            .FirstOrDefaultAsync(r => r.Id == id)
            ?? throw new NotFoundException($"Recipe '{id}' not found.");

        recipe.Status = "RETIRED";
        recipe.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        await _auditLogService.LogAsync("RETIRE", "Recipe", recipe.Id, null, new
        {
            recipe.ProductId,
            recipe.Version,
            Status = "RETIRED"
        }, userId, ipAddress);

        return await GetByIdAsync(recipe.Id);
    }

    public async Task<RecipeScalingResultDto> CalculateRequirementsAsync(Guid recipeId, decimal targetOutputQuantity)
    {
        if (targetOutputQuantity <= 0)
            throw new ValidationException("Target output quantity must be greater than zero.");

        var recipe = await _dbContext.Recipes
            .AsNoTracking()
            .Include(r => r.Product)
            .Include(r => r.OutputUnit)
            .Include(r => r.Lines).ThenInclude(l => l.Material).ThenInclude(m => m.Unit)
            .Include(r => r.Lines).ThenInclude(l => l.Unit)
            .FirstOrDefaultAsync(r => r.Id == recipeId)
            ?? throw new NotFoundException($"Recipe '{recipeId}' not found.");

        var scaleFactor = targetOutputQuantity / recipe.OutputQuantity;
        var now = DateTime.UtcNow;

        // Fetch all active unit conversions for the materials involved
        var materialIds = recipe.Lines.Select(l => l.MaterialId).Distinct().ToList();
        var conversions = await _dbContext.UnitConversions
            .AsNoTracking()
            .Where(uc => uc.MaterialId == null || materialIds.Contains(uc.MaterialId.Value))
            .ToListAsync();

        // Fetch current available non-expired stock for all materials in the recipe
        // Stock must have batch.Status IN ('AVAILABLE', 'LEGACY') and not expired
        var stockData = await _dbContext.InventoryStocks
            .AsNoTracking()
            .Where(s => materialIds.Contains(s.MaterialId))
            .Where(s => s.Batch.Status == "AVAILABLE" || s.Batch.Status == "LEGACY")
            .Where(s => s.Batch.ExpiryDate == null || s.Batch.ExpiryDate > now)
            .GroupBy(s => s.MaterialId)
            .Select(g => new
            {
                MaterialId = g.Key,
                AvailableStock = g.Sum(s => s.Quantity - s.ReservedQuantity)
            })
            .ToListAsync();

        var stockMap = stockData.ToDictionary(s => s.MaterialId, s => s.AvailableStock);

        var result = new RecipeScalingResultDto
        {
            RecipeId = recipe.Id,
            RecipeName = recipe.Name,
            ProductId = recipe.ProductId,
            ProductCode = recipe.Product.MaterialCode,
            ProductName = recipe.Product.Name,
            BaseOutputQuantity = recipe.OutputQuantity,
            TargetOutputQuantity = targetOutputQuantity,
            OutputUnitAbbreviation = recipe.OutputUnit.Abbreviation,
            ScaleFactor = scaleFactor,
            HasShortage = false
        };

        foreach (var line in recipe.Lines)
        {
            var scaledQty = line.Quantity * scaleFactor;
            var grossInRecipeUnit = scaledQty * (1m + (line.AllowedWastagePercentage / 100m));

            // Convert to stock unit
            var (conversionFactor, totalInStockUnit) = ConvertToStockUnit(
                grossInRecipeUnit,
                line.UnitId,
                line.Material.UnitId,
                line.MaterialId,
                line.Material.Name,
                line.Unit.Abbreviation,
                line.Material.Unit.Abbreviation,
                conversions);

            stockMap.TryGetValue(line.MaterialId, out var availableStock);
            if (availableStock < 0) availableStock = 0m;

            var isShort = availableStock < totalInStockUnit;
            var shortage = isShort ? totalInStockUnit - availableStock : 0m;

            if (isShort)
            {
                result.HasShortage = true;
            }

            result.Ingredients.Add(new RequiredIngredientDto
            {
                MaterialId = line.MaterialId,
                MaterialCode = line.Material.MaterialCode,
                MaterialName = line.Material.Name,
                MaterialType = line.Material.MaterialType,
                ScaledQuantity = scaledQty,
                RecipeUnitId = line.UnitId,
                RecipeUnitAbbreviation = line.Unit.Abbreviation,
                AllowedWastagePercentage = line.AllowedWastagePercentage,
                GrossRequiredInRecipeUnit = grossInRecipeUnit,
                StockUnitId = line.Material.UnitId,
                StockUnitAbbreviation = line.Material.Unit.Abbreviation,
                ConversionFactor = conversionFactor,
                TotalRequiredInStockUnit = totalInStockUnit,
                AvailableNonExpiredStock = availableStock,
                ShortageQuantity = shortage,
                IsShort = isShort,
                WarningMessage = isShort ? $"Short by {shortage:0.##} {line.Material.Unit.Abbreviation}" : null
            });
        }

        return result;
    }

    private static (decimal Factor, decimal TotalInStockUnit) ConvertToStockUnit(
        decimal quantityInRecipeUnit,
        Guid recipeUnitId,
        Guid stockUnitId,
        Guid materialId,
        string materialName,
        string recipeUnitAbbr,
        string stockUnitAbbr,
        List<UnitConversion> conversions)
    {
        if (recipeUnitId == stockUnitId)
        {
            return (1m, quantityInRecipeUnit);
        }

        // 1. Material-specific direct
        var matDirect = conversions.FirstOrDefault(c =>
            c.MaterialId == materialId && c.FromUnitId == recipeUnitId && c.ToUnitId == stockUnitId);
        if (matDirect != null && matDirect.Factor > 0)
        {
            return (matDirect.Factor, quantityInRecipeUnit * matDirect.Factor);
        }

        // 2. Material-specific inverse
        var matInverse = conversions.FirstOrDefault(c =>
            c.MaterialId == materialId && c.FromUnitId == stockUnitId && c.ToUnitId == recipeUnitId);
        if (matInverse != null && matInverse.Factor > 0)
        {
            var factor = 1m / matInverse.Factor;
            return (factor, quantityInRecipeUnit / matInverse.Factor);
        }

        // 3. Global direct
        var globDirect = conversions.FirstOrDefault(c =>
            c.MaterialId == null && c.FromUnitId == recipeUnitId && c.ToUnitId == stockUnitId);
        if (globDirect != null && globDirect.Factor > 0)
        {
            return (globDirect.Factor, quantityInRecipeUnit * globDirect.Factor);
        }

        // 4. Global inverse
        var globInverse = conversions.FirstOrDefault(c =>
            c.MaterialId == null && c.FromUnitId == stockUnitId && c.ToUnitId == recipeUnitId);
        if (globInverse != null && globInverse.Factor > 0)
        {
            var factor = 1m / globInverse.Factor;
            return (factor, quantityInRecipeUnit / globInverse.Factor);
        }

        throw new ValidationException(
            $"Cannot convert recipe unit '{recipeUnitAbbr}' to stock unit '{stockUnitAbbr}' for material '{materialName}'. " +
            "No unit conversion entry exists in the system.");
    }

    /// <summary>
    /// Validates that adding/updating a recipe does not create a direct or indirect circular dependency.
    /// E.g. A -> A, A -> B -> A, or A -> B -> C -> A.
    /// </summary>
    public async Task ValidateNoCircularDependencyAsync(
        Guid productId,
        IEnumerable<Guid> ingredientMaterialIds,
        Guid? currentRecipeId = null)
    {
        // 1. Direct circular dependency
        if (ingredientMaterialIds.Contains(productId))
        {
            throw new ValidationException(
                "Circular recipe dependency: A product cannot be an ingredient in its own recipe.");
        }

        // 2. Indirect circular dependency: DFS traversal
        var visited = new HashSet<Guid>();
        foreach (var ingId in ingredientMaterialIds)
        {
            await CheckCycleDfsAsync(ingId, productId, visited, currentRecipeId);
        }
    }

    private async Task CheckCycleDfsAsync(
        Guid currentMaterialId,
        Guid rootProductId,
        HashSet<Guid> visited,
        Guid? currentRecipeId)
    {
        if (currentMaterialId == rootProductId)
        {
            var rootMat = await _dbContext.Materials.FindAsync(rootProductId);
            var rootName = rootMat?.Name ?? rootProductId.ToString();
            throw new ValidationException(
                $"Circular recipe dependency detected: Material '{rootName}' is indirectly referenced in the recipe dependency chain.");
        }

        if (!visited.Add(currentMaterialId))
            return;

        // Fetch sub-recipes for currentMaterialId (active or draft)
        var subRecipes = await _dbContext.Recipes
            .AsNoTracking()
            .Where(r => r.ProductId == currentMaterialId && r.Status != "RETIRED")
            .Where(r => currentRecipeId == null || r.Id != currentRecipeId.Value)
            .Include(r => r.Lines)
            .ToListAsync();

        foreach (var subRecipe in subRecipes)
        {
            foreach (var line in subRecipe.Lines)
            {
                await CheckCycleDfsAsync(line.MaterialId, rootProductId, visited, currentRecipeId);
            }
        }
    }
}
