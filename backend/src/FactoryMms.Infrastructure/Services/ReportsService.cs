using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Inventory;
using FactoryMms.Application.DTOs.Reports;
using FactoryMms.Application.Interfaces;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FactoryMms.Infrastructure.Services;

/// <summary>
/// Read-only reporting and dashboard analytics service.
/// Adheres strictly to non-negotiable rules:
/// 1. Reuses Phase 7 StockStatus.Compute helper.
/// 2. NEVER sums quantities across different materials/units.
/// </summary>
public class ReportsService : IReportsService
{
    private readonly AppDbContext _db;

    public ReportsService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync()
    {
        var now = DateTime.UtcNow;
        var todayStart = now.Date;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var dto = new DashboardSummaryDto();

        // Requests counts
        dto.TotalRequestsToday = await _db.MaterialRequests
            .AsNoTracking()
            .CountAsync(r => r.RequestedAt >= todayStart);

        dto.TotalRequestsThisMonth = await _db.MaterialRequests
            .AsNoTracking()
            .CountAsync(r => r.RequestedAt >= monthStart);

        dto.PendingCheckCount = await _db.MaterialRequests
            .AsNoTracking()
            .CountAsync(r => r.Status == "PENDING_CHECK");

        dto.PendingApprovalCount = await _db.MaterialRequests
            .AsNoTracking()
            .CountAsync(r => r.Status == "PENDING_APPROVAL");

        dto.ReadyForGateCount = await _db.MaterialRequests
            .AsNoTracking()
            .CountAsync(r => r.Status == "READY_FOR_GATE");

        dto.CompletedToday = await _db.MaterialRequests
            .AsNoTracking()
            .CountAsync(r => r.Status == "COMPLETED" && (r.CompletedAt >= todayStart || r.UpdatedAt >= todayStart));

        dto.RejectedToday = await _db.MaterialRequests
            .AsNoTracking()
            .CountAsync(r => r.Status.StartsWith("REJECTED") && r.UpdatedAt >= todayStart);

        // Inventory counts using Phase 7 StockStatus helper
        dto.ActiveMaterials = await _db.Materials
            .AsNoTracking()
            .CountAsync(m => m.IsActive);

        var stocks = await _db.Materials
            .AsNoTracking()
            .Where(m => m.IsActive)
            .Select(m => new
            {
                m.Id,
                m.MinimumStock,
                m.MaximumStock,
                StockQty = m.InventoryStock != null ? m.InventoryStock.Quantity : 0m
            })
            .ToListAsync();

        int lowCount = 0;
        int outCount = 0;
        int overCount = 0;
        foreach (var s in stocks)
        {
            var st = StockStatus.Compute(s.StockQty, s.MinimumStock, s.MaximumStock);
            if (st == StockStatus.Low) lowCount++;
            else if (st == StockStatus.OutOfStock) outCount++;
            else if (st == StockStatus.Overstock) overCount++;
        }

        dto.LowStockMaterials = lowCount;
        dto.OutOfStockMaterials = outCount;
        dto.OverstockMaterials = overCount;

        // Transactions today: count of movements (NEVER cross-unit quantity sum)
        dto.MovementsTodayInCount = await _db.InventoryTransactions
            .AsNoTracking()
            .CountAsync(t => t.TransactionType == "IN" && t.CreatedAt >= todayStart);

        dto.MovementsTodayOutCount = await _db.InventoryTransactions
            .AsNoTracking()
            .CountAsync(t => t.TransactionType == "OUT" && t.CreatedAt >= todayStart);

        // Last 7 days daily activity: movement counts per day
        var sevenDaysAgo = todayStart.AddDays(-6);
        var recentTx = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(t => t.CreatedAt >= sevenDaysAgo)
            .Select(t => new
            {
                Date = t.CreatedAt.Date,
                t.TransactionType
            })
            .ToListAsync();

        var dailyPoints = new List<DailyActivityPoint>();
        for (int i = 0; i < 7; i++)
        {
            var day = sevenDaysAgo.AddDays(i);
            var dayTx = recentTx.Where(t => t.Date == day).ToList();

            dailyPoints.Add(new DailyActivityPoint
            {
                Date = day.ToString("yyyy-MM-dd"),
                InCount = dayTx.Count(t => t.TransactionType == "IN"),
                OutCount = dayTx.Count(t => t.TransactionType == "OUT")
            });
        }
        dto.Last7DaysActivity = dailyPoints;

        // Top materials this month (per-material volume with its own unit)
        var monthTx = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(t => t.CreatedAt >= monthStart)
            .Include(t => t.Material)
                .ThenInclude(m => m.Unit)
            .GroupBy(t => new
            {
                t.MaterialId,
                t.Material.MaterialCode,
                t.Material.Name,
                Unit = t.Material.Unit.Abbreviation
            })
            .Select(g => new TopMaterialMovement
            {
                MaterialCode = g.Key.MaterialCode,
                MaterialName = g.Key.Name,
                UnitAbbreviation = g.Key.Unit,
                TotalIn = g.Where(x => x.TransactionType == "IN").Sum(x => x.Quantity),
                TotalOut = g.Where(x => x.TransactionType == "OUT").Sum(x => x.Quantity),
                MovementCount = g.Count()
            })
            .OrderByDescending(x => x.TotalIn + x.TotalOut)
            .Take(5)
            .ToListAsync();

        dto.TopMaterialsThisMonth = monthTx;

        return dto;
    }

    public async Task<MovementReportResult> GetMovementReportAsync(MovementReportFilterParams filter)
    {
        var query = _db.InventoryTransactions
            .AsNoTracking()
            .Include(t => t.Material)
                .ThenInclude(m => m.Unit)
            .Include(t => t.Material)
                .ThenInclude(m => m.Category)
            .Include(t => t.PerformedByNavigation)
            .Include(t => t.Request)
            .AsQueryable();

        if (filter.From.HasValue)
            query = query.Where(t => t.CreatedAt >= filter.From.Value);

        if (filter.To.HasValue)
            query = query.Where(t => t.CreatedAt <= filter.To.Value.AddDays(1).AddSeconds(-1));

        if (!string.IsNullOrWhiteSpace(filter.Type))
            query = query.Where(t => t.TransactionType == filter.Type.ToUpper());

        if (!string.IsNullOrWhiteSpace(filter.CategoryId) && Guid.TryParse(filter.CategoryId, out var catId))
            query = query.Where(t => t.Material.CategoryId == catId);

        Guid? singleMaterialGuid = null;
        if (!string.IsNullOrWhiteSpace(filter.MaterialId) && Guid.TryParse(filter.MaterialId, out var matId))
        {
            singleMaterialGuid = matId;
            query = query.Where(t => t.MaterialId == matId);
        }

        var totalCount = await query.CountAsync();
        var totalInCount = await query.CountAsync(t => t.TransactionType == "IN");
        var totalOutCount = await query.CountAsync(t => t.TransactionType == "OUT");

        // ONLY calculate total quantities if filtered to a SINGLE material (to avoid cross-unit sum)
        decimal? filteredTotalIn = null;
        decimal? filteredTotalOut = null;
        string? filteredUnit = null;

        if (singleMaterialGuid.HasValue)
        {
            filteredTotalIn = await query.Where(t => t.TransactionType == "IN").SumAsync(t => (decimal?)t.Quantity) ?? 0m;
            filteredTotalOut = await query.Where(t => t.TransactionType == "OUT").SumAsync(t => (decimal?)t.Quantity) ?? 0m;

            var mat = await _db.Materials.AsNoTracking().Include(m => m.Unit).FirstOrDefaultAsync(m => m.Id == singleMaterialGuid.Value);
            filteredUnit = mat?.Unit?.Abbreviation;
        }

        var page = filter.Page < 1 ? 1 : filter.Page;
        var pageSize = filter.PageSize < 1 ? 50 : filter.PageSize > 500 ? 500 : filter.PageSize;
        var skip = (page - 1) * pageSize;

        var items = await query
            .OrderByDescending(t => t.Seq)
            .Skip(skip)
            .Take(pageSize)
            .Select(t => new MovementReportRow
            {
                TransactionId = t.Id,
                Seq = t.Seq,
                RequestNo = t.Request != null ? t.Request.RequestNo : "-",
                TransactionType = t.TransactionType,
                MaterialCode = t.Material.MaterialCode,
                MaterialName = t.Material.Name,
                UnitAbbreviation = t.Material.Unit.Abbreviation,
                CategoryName = t.Material.Category.Name,
                Quantity = t.Quantity,
                QuantityBefore = t.QuantityBefore,
                QuantityAfter = t.QuantityAfter,
                PerformedByName = t.PerformedByNavigation.FullName,
                CreatedAt = t.CreatedAt
            })
            .ToListAsync();

        return new MovementReportResult
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalInCount = totalInCount,
            TotalOutCount = totalOutCount,
            TotalTransactions = totalCount,
            FilteredMaterialTotalIn = filteredTotalIn,
            FilteredMaterialTotalOut = filteredTotalOut,
            FilteredMaterialUnit = filteredUnit
        };
    }

    public async Task<StockReportResult> GetStockReportAsync(StockReportFilterParams? filter = null)
    {
        var matQuery = _db.Materials
            .AsNoTracking()
            .Include(m => m.Category)
            .Include(m => m.Unit)
            .Include(m => m.InventoryStock)
            .Where(m => m.IsActive);

        if (!string.IsNullOrWhiteSpace(filter?.CategoryId) && Guid.TryParse(filter.CategoryId, out var catId))
            matQuery = matQuery.Where(m => m.CategoryId == catId);

        if (!string.IsNullOrWhiteSpace(filter?.Search))
        {
            var s = filter.Search.Trim().ToLower();
            matQuery = matQuery.Where(m => m.Name.ToLower().Contains(s) || m.MaterialCode.ToLower().Contains(s));
        }

        var rawMaterials = await matQuery
            .OrderBy(m => m.Category.Name)
            .ThenBy(m => m.Name)
            .Select(m => new
            {
                m.Id,
                m.MaterialCode,
                MaterialName = m.Name,
                CategoryName = m.Category.Name,
                UnitAbbreviation = m.Unit.Abbreviation,
                CurrentStock = m.InventoryStock != null ? m.InventoryStock.Quantity : 0m,
                m.MinimumStock,
                m.MaximumStock,
                StockUpdatedAt = m.InventoryStock != null ? m.InventoryStock.UpdatedAt : m.CreatedAt
            })
            .ToListAsync();

        var materialIds = rawMaterials.Select(m => m.Id).ToList();
        var lastTransactions = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(t => materialIds.Contains(t.MaterialId))
            .GroupBy(t => t.MaterialId)
            .Select(g => new
            {
                MaterialId = g.Key,
                LastMovement = g.Max(t => t.CreatedAt)
            })
            .ToDictionaryAsync(x => x.MaterialId, x => x.LastMovement);

        var rows = new List<StockReportRow>();
        int lowStock = 0;
        int outOfStock = 0;
        int overStock = 0;

        foreach (var m in rawMaterials)
        {
            // Call Phase 7 StockStatus helper directly
            var status = StockStatus.Compute(m.CurrentStock, m.MinimumStock, m.MaximumStock);
            if (status == StockStatus.Low) lowStock++;
            else if (status == StockStatus.OutOfStock) outOfStock++;
            else if (status == StockStatus.Overstock) overCount(ref overStock);

            var lastMovement = lastTransactions.TryGetValue(m.Id, out var dt) ? dt : m.StockUpdatedAt;

            rows.Add(new StockReportRow
            {
                MaterialCode = m.MaterialCode,
                MaterialName = m.MaterialName,
                CategoryName = m.CategoryName,
                UnitAbbreviation = m.UnitAbbreviation,
                CurrentStock = m.CurrentStock,
                MinimumStock = m.MinimumStock,
                MaximumStock = m.MaximumStock,
                StockStatus = status,
                LastMovementAt = lastMovement
            });
        }

        if (!string.IsNullOrWhiteSpace(filter?.Status))
        {
            var targetStatus = filter.Status.Trim().ToUpper();
            rows = rows.Where(r => r.StockStatus.Equals(targetStatus, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return new StockReportResult
        {
            Items = rows,
            TotalMaterials = rows.Count,
            LowStockCount = lowStock,
            OutOfStockCount = outOfStock,
            OverStockCount = overStock,
            GeneratedAt = DateTime.UtcNow
        };
    }

    private static void overCount(ref int c) => c++;

    public async Task<RequestReportResult> GetRequestReportAsync(RequestReportFilterParams filter)
    {
        var query = _db.RequestItems
            .AsNoTracking()
            .Include(i => i.Request)
                .ThenInclude(r => r.RequestedByNavigation)
            .Include(i => i.Material)
            .AsQueryable();

        if (filter.From.HasValue)
            query = query.Where(i => i.Request.RequestedAt >= filter.From.Value);

        if (filter.To.HasValue)
            query = query.Where(i => i.Request.RequestedAt <= filter.To.Value.AddDays(1).AddSeconds(-1));

        if (!string.IsNullOrWhiteSpace(filter.Type))
            query = query.Where(i => i.Request.RequestType == filter.Type.ToUpper());

        if (!string.IsNullOrWhiteSpace(filter.Status))
            query = query.Where(i => i.Request.Status == filter.Status);

        var totalCount = await query.CountAsync();

        var reqQuery = _db.MaterialRequests.AsNoTracking().AsQueryable();
        if (filter.From.HasValue)
            reqQuery = reqQuery.Where(r => r.RequestedAt >= filter.From.Value);
        if (filter.To.HasValue)
            reqQuery = reqQuery.Where(r => r.RequestedAt <= filter.To.Value.AddDays(1).AddSeconds(-1));
        if (!string.IsNullOrWhiteSpace(filter.Type))
            reqQuery = reqQuery.Where(r => r.RequestType == filter.Type.ToUpper());
        if (!string.IsNullOrWhiteSpace(filter.Status))
            reqQuery = reqQuery.Where(r => r.Status == filter.Status);

        var totalIn = await reqQuery.CountAsync(r => r.RequestType == "IN");
        var totalOut = await reqQuery.CountAsync(r => r.RequestType == "OUT");
        var totalCompleted = await reqQuery.CountAsync(r => r.Status == "COMPLETED");
        var totalRejected = await reqQuery.CountAsync(r => r.Status.StartsWith("REJECTED"));

        var page = filter.Page < 1 ? 1 : filter.Page;
        var pageSize = filter.PageSize < 1 ? 50 : filter.PageSize > 500 ? 500 : filter.PageSize;
        var skip = (page - 1) * pageSize;

        var items = await query
            .OrderByDescending(i => i.Request.RequestedAt)
            .ThenBy(i => i.CreatedAt)
            .Skip(skip)
            .Take(pageSize)
            .Select(i => new RequestReportRow
            {
                RequestNo = i.Request.RequestNo,
                RequestType = i.Request.RequestType,
                Status = i.Request.Status,
                RequestedByName = i.Request.RequestedByNavigation.FullName,
                MaterialName = i.Material.Name,
                RequestedQty = i.RequestedQuantity,
                ActualQty = i.ActualQuantity,
                ConfirmedQty = i.ConfirmedQuantity,
                RequestedAt = i.Request.RequestedAt,
                CompletedAt = i.Request.CompletedAt
            })
            .ToListAsync();

        return new RequestReportResult
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalIn = totalIn,
            TotalOut = totalOut,
            TotalCompleted = totalCompleted,
            TotalRejected = totalRejected
        };
    }
}
