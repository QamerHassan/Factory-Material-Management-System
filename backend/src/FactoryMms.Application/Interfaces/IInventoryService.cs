using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Inventory;

namespace FactoryMms.Application.Interfaces;

public interface IInventoryService
{
    Task<InventorySummaryDto> GetSummaryAsync();
    Task<PagedResult<StockItemDto>> GetStockListAsync(StockFilterParams filter);
    Task<MaterialStockDetailDto> GetMaterialDetailAsync(Guid materialId);
    Task<MaterialLedgerStatementDto> GetMaterialLedgerAsync(Guid materialId, MaterialLedgerParams query);
    Task<GlobalTransactionResultDto> GetGlobalTransactionsAsync(GlobalTransactionFilterParams filter);
    Task<ReconcileResultDto> ReconcileInventoryAsync(Guid adminUserId, string? clientIp);
    Task<List<ReconcileRunDto>> GetReconcileRunsAsync();
}
