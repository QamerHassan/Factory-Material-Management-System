using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Reports;

namespace FactoryMms.Application.Interfaces;

/// <summary>
/// Reports and dashboard analytics service (Phase 8).
/// All methods are strictly read-only.
/// </summary>
public interface IReportsService
{
    Task<DashboardSummaryDto> GetDashboardSummaryAsync();
    Task<MovementReportResult> GetMovementReportAsync(MovementReportFilterParams filter);
    Task<StockReportResult> GetStockReportAsync(StockReportFilterParams? filter = null);
    Task<RequestReportResult> GetRequestReportAsync(RequestReportFilterParams filter);
}
