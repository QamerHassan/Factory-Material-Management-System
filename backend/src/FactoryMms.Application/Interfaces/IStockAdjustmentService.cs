using System;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Inventory;

namespace FactoryMms.Application.Interfaces;

public interface IStockAdjustmentService
{
    Task<StockAdjustmentDto> CreateAdjustmentAsync(CreateAdjustmentDto dto, Guid userId);
    Task<PagedResult<StockAdjustmentDto>> GetAdjustmentsAsync(StockAdjustmentFilterParams filter);
    Task<StockAdjustmentDto> GetAdjustmentByIdAsync(Guid id);
    Task<StockAdjustmentDto> DecideAdjustmentAsync(Guid id, DecideAdjustmentDto dto, Guid managerUserId);
}
