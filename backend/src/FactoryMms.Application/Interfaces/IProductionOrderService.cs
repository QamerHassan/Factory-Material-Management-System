using System;
using System.Threading;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.ProductionOrders;

namespace FactoryMms.Application.Interfaces;

public interface IProductionOrderService
{
    Task<PagedResult<ProductionOrderDto>> GetAllAsync(ProductionOrderFilterParams filter);
    Task<ProductionOrderDto> GetByIdAsync(Guid id);
    Task<ProductionOrderDto> CreateAsync(CreateProductionOrderDto dto, Guid userId);
    Task<ProductionOrderDto> SubmitAsync(Guid id, Guid userId, string? remarks = null);
    Task<ProductionOrderDto> ApproveAsync(Guid id, Guid managerId, string? remarks = null);
    Task<ProductionOrderDto> RejectAsync(Guid id, Guid managerId, string reason);
    Task<ProductionOrderDto> CancelAsync(Guid id, Guid userId, string reason);
    Task<ProductionOrderDto> StartAsync(Guid id, Guid userId, string? remarks = null);
    Task<int> ExpireStaleApprovedOrdersAsync(int? expiryHours = null, DateTime? asOf = null, CancellationToken cancellationToken = default);
}
