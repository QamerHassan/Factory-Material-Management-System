using System;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Recipes;

namespace FactoryMms.Application.Interfaces;

public interface IRecipeService
{
    Task<PagedResult<RecipeDto>> GetAllAsync(RecipeFilterParams filter);
    Task<RecipeDto> GetByIdAsync(Guid id);
    Task<RecipeDto?> GetActiveByProductAsync(Guid productId);
    Task<RecipeDto> CreateAsync(CreateRecipeDto dto, Guid? userId = null, string? ipAddress = null);
    Task<RecipeDto> UpdateAsync(Guid id, UpdateRecipeDto dto, Guid? userId = null, string? ipAddress = null);
    Task<RecipeDto> ActivateAsync(Guid id, Guid? userId = null, string? ipAddress = null);
    Task<RecipeDto> RetireAsync(Guid id, Guid? userId = null, string? ipAddress = null);
    Task<RecipeScalingResultDto> CalculateRequirementsAsync(Guid recipeId, decimal targetOutputQuantity);
}
