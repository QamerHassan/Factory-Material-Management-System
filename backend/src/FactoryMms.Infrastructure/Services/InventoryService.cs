using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Inventory;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class InventoryService : IInventoryService
{
    private readonly AppDbContext _db;
    private readonly ILogger<InventoryService> _logger;

    public InventoryService(AppDbContext db, ILogger<InventoryService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<InventorySummaryDto> GetSummaryAsync()
    {
        var activeMaterials = await _db.Materials
            .AsNoTracking()
            .Include(m => m.StockRows)
                .ThenInclude(s => s.Batch)
            .Where(m => m.IsActive)
            .ToListAsync();

        int lowCount = 0;
        int outCount = 0;
        int overstockCount = 0;

        foreach (var mat in activeMaterials)
        {
            var usableQty = mat.StockRows
                .Where(r => r.Batch == null || r.Batch.Status == "AVAILABLE" || r.Batch.Status == "LEGACY")
                .Sum(r => r.Quantity);
            var status = StockStatus.Compute(usableQty, mat.MinimumStock, mat.MaximumStock);
            if (status == StockStatus.OutOfStock)
                outCount++;
            else if (status == StockStatus.Low)
                lowCount++;
            else if (status == StockStatus.Overstock)
                overstockCount++;
        }

        var todayUtc = DateTime.UtcNow.Date;
        var tomorrowUtc = todayUtc.AddDays(1);

        var movementsTodayIn = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(t => t.TransactionType == "IN" && t.CreatedAt >= todayUtc && t.CreatedAt < tomorrowUtc)
            .CountAsync();

        var movementsTodayOut = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(t => t.TransactionType == "OUT" && t.CreatedAt >= todayUtc && t.CreatedAt < tomorrowUtc)
            .CountAsync();

        var lastMovement = await _db.InventoryTransactions
            .AsNoTracking()
            .MaxAsync(t => (DateTime?)t.CreatedAt);

        return new InventorySummaryDto
        {
            ActiveMaterialsCount = activeMaterials.Count,
            LowStockCount = lowCount,
            OutOfStockCount = outCount,
            OverstockCount = overstockCount,
            MovementsTodayInCount = movementsTodayIn,
            MovementsTodayOutCount = movementsTodayOut,
            LastMovementAt = lastMovement
        };
    }

    public async Task<PagedResult<StockItemDto>> GetStockListAsync(StockFilterParams filter)
    {
        var query = _db.Materials
            .AsNoTracking()
            .Include(m => m.Category)
            .Include(m => m.Unit)
            .Include(m => m.StockRows)
                .ThenInclude(s => s.Batch)
            .AsQueryable();

        if (!filter.IncludeInactive)
        {
            query = query.Where(m => m.IsActive);
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(m => m.CategoryId == filter.CategoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim().ToLower();
            query = query.Where(m => m.MaterialCode.ToLower().Contains(s) || m.Name.ToLower().Contains(s));
        }

        var materials = await query.ToListAsync();

        // 1. Pending IN and OUT quantities for requests currently in READY_FOR_GATE
        var pendingQuantities = await _db.RequestItems
            .AsNoTracking()
            .Where(i => i.Request.Status == RequestStatus.ReadyForGate)
            .GroupBy(i => new { i.MaterialId, i.Request.RequestType })
            .Select(g => new
            {
                g.Key.MaterialId,
                g.Key.RequestType,
                TotalQty = g.Sum(x => x.ActualQuantity ?? x.RequestedQuantity)
            })
            .ToListAsync();

        var pendingInMap = pendingQuantities
            .Where(p => p.RequestType == RequestType.In)
            .ToDictionary(p => p.MaterialId, p => p.TotalQty);

        var pendingOutMap = pendingQuantities
            .Where(p => p.RequestType == RequestType.Out)
            .ToDictionary(p => p.MaterialId, p => p.TotalQty);

        // 2. Last movement per material
        var lastMovements = await _db.InventoryTransactions
            .AsNoTracking()
            .GroupBy(t => t.MaterialId)
            .Select(g => new { MaterialId = g.Key, LastAt = g.Max(x => x.CreatedAt) })
            .ToDictionaryAsync(x => x.MaterialId, x => x.LastAt);

        // Map to StockItemDto
        var items = materials.Select(m =>
        {
            var reservedQty = m.StockRows.Sum(r => r.ReservedQuantity);
            var qty = m.StockRows.Sum(r => r.Quantity);
            var usableQty = m.StockRows
                .Where(r => (r.Batch == null || r.Batch.Status == "AVAILABLE" || r.Batch.Status == "LEGACY") &&
                            (r.Batch == null || r.Batch.ExpiryDate == null || r.Batch.ExpiryDate > DateTime.UtcNow))
                .Sum(r => r.AvailableQuantity);
            var availableQty = usableQty;
            var status = StockStatus.Compute(usableQty, m.MinimumStock, m.MaximumStock);
            pendingInMap.TryGetValue(m.Id, out var pendIn);
            pendingOutMap.TryGetValue(m.Id, out var pendOut);
            lastMovements.TryGetValue(m.Id, out var lastAt);

            return new StockItemDto
            {
                MaterialId = m.Id,
                MaterialCode = m.MaterialCode,
                MaterialName = m.Name,
                CategoryId = m.CategoryId,
                CategoryName = m.Category?.Name ?? "",
                UnitId = m.UnitId,
                UnitName = m.Unit?.Name ?? "",
                UnitAbbreviation = m.Unit?.Abbreviation ?? "",
                QuantityOnHand = qty,
                ReservedQuantity = reservedQty,
                AvailableQuantity = availableQty,
                MinimumStock = m.MinimumStock,
                MaximumStock = m.MaximumStock,
                Status = status,
                LastMovementAt = lastAt == default ? null : lastAt,
                PendingInQuantity = pendIn,
                PendingOutQuantity = pendOut,
                IsActive = m.IsActive
            };
        }).ToList();

        // Status filter
        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var targetStatus = filter.Status.Trim().ToUpperInvariant();
            items = items.Where(i => i.Status.Equals(targetStatus, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        // Sorting
        var sortBy = (filter.SortBy ?? "materialCode").ToLowerInvariant();
        items = sortBy switch
        {
            "name" => filter.SortDescending ? items.OrderByDescending(i => i.MaterialName).ToList() : items.OrderBy(i => i.MaterialName).ToList(),
            "quantity" => filter.SortDescending ? items.OrderByDescending(i => i.QuantityOnHand).ToList() : items.OrderBy(i => i.QuantityOnHand).ToList(),
            "status" => filter.SortDescending ? items.OrderByDescending(i => i.Status).ToList() : items.OrderBy(i => i.Status).ToList(),
            "lastmovementat" => filter.SortDescending ? items.OrderByDescending(i => i.LastMovementAt).ToList() : items.OrderBy(i => i.LastMovementAt).ToList(),
            _ => filter.SortDescending ? items.OrderByDescending(i => i.MaterialCode).ToList() : items.OrderBy(i => i.MaterialCode).ToList()
        };

        var totalCount = items.Count;
        var pagedItems = items
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToList();

        return new PagedResult<StockItemDto>
        {
            Items = pagedItems,
            TotalCount = totalCount,
            Page = filter.Page,
            PageSize = filter.PageSize
        };
    }

    public async Task<MaterialStockDetailDto> GetMaterialDetailAsync(Guid materialId)
    {
        var mat = await _db.Materials
            .AsNoTracking()
            .Include(m => m.Category)
            .Include(m => m.Unit)
            .Include(m => m.StockRows)
            .FirstOrDefaultAsync(m => m.Id == materialId)
            ?? throw new KeyNotFoundException($"Material with ID '{materialId}' not found.");

        var qtyOnHand = mat.StockRows.Sum(r => r.Quantity);
        var status = StockStatus.Compute(qtyOnHand, mat.MinimumStock, mat.MaximumStock);

        // Last 10 movements
        var lastMovements = await _db.InventoryTransactions
            .AsNoTracking()
            .Include(t => t.PerformedByNavigation)
            .Include(t => t.Request)
            .Where(t => t.MaterialId == materialId)
            .OrderByDescending(t => t.Seq)
            .Take(10)
            .Select(t => new MaterialMovementDto
            {
                Id = t.Id,
                Seq = t.Seq,
                TransactionType = t.TransactionType,
                Quantity = t.Quantity,
                QuantityBefore = t.QuantityBefore,
                QuantityAfter = t.QuantityAfter,
                RequestId = t.RequestId,
                RequestNo = t.Request != null ? t.Request.RequestNo : null,
                PerformedById = t.PerformedBy,
                PerformedByName = t.PerformedByNavigation != null ? t.PerformedByNavigation.FullName : "",
                CreatedAt = t.CreatedAt
            })
            .ToListAsync();

        // 30 days movement counts
        var startDate = DateTime.UtcNow.Date.AddDays(-29);
        var txIn30Days = await _db.InventoryTransactions
            .AsNoTracking()
            .Where(t => t.MaterialId == materialId && t.CreatedAt >= startDate)
            .ToListAsync();

        var dailyCounts = new List<DailyMovementCountDto>();
        for (int i = 0; i < 30; i++)
        {
            var day = startDate.AddDays(i);
            var nextDay = day.AddDays(1);
            var dayTxs = txIn30Days.Where(t => t.CreatedAt >= day && t.CreatedAt < nextDay).ToList();

            dailyCounts.Add(new DailyMovementCountDto
            {
                Date = day.ToString("yyyy-MM-dd"),
                InCount = dayTxs.Count(t => t.TransactionType == "IN"),
                OutCount = dayTxs.Count(t => t.TransactionType == "OUT"),
                AdjustmentCount = dayTxs.Count(t => t.TransactionType == "ADJUSTMENT")
            });
        }

        return new MaterialStockDetailDto
        {
            MaterialId = mat.Id,
            MaterialCode = mat.MaterialCode,
            MaterialName = mat.Name,
            Description = mat.Description,
            IsActive = mat.IsActive,
            CategoryId = mat.CategoryId,
            CategoryName = mat.Category?.Name ?? "",
            UnitId = mat.UnitId,
            UnitName = mat.Unit?.Name ?? "",
            UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
            MinimumStock = mat.MinimumStock,
            MaximumStock = mat.MaximumStock,
            QuantityOnHand = qtyOnHand,
            Status = status,
            LastMovements = lastMovements,
            DailyMovementCounts = dailyCounts,
            Batches = await GetMaterialBatchesAsync(materialId)
        };
    }

    public async Task<MaterialLedgerStatementDto> GetMaterialLedgerAsync(Guid materialId, MaterialLedgerParams query)
    {
        var mat = await _db.Materials
            .AsNoTracking()
            .Include(m => m.Unit)
            .FirstOrDefaultAsync(m => m.Id == materialId)
            ?? throw new KeyNotFoundException($"Material with ID '{materialId}' not found.");

        // Opening balance calculation
        decimal openingBalance = 0m;
        if (query.From.HasValue)
        {
            var lastTxBefore = await _db.InventoryTransactions
                .AsNoTracking()
                .Where(t => t.MaterialId == materialId && t.CreatedAt < query.From.Value)
                .OrderByDescending(t => t.Seq)
                .FirstOrDefaultAsync();

            openingBalance = lastTxBefore?.QuantityAfter ?? 0m;
        }

        var txQuery = _db.InventoryTransactions
            .AsNoTracking()
            .Include(t => t.PerformedByNavigation)
            .Include(t => t.Request)
            .Include(t => t.Batch)
            .Where(t => t.MaterialId == materialId);

        if (query.From.HasValue)
            txQuery = txQuery.Where(t => t.CreatedAt >= query.From.Value);

        if (query.To.HasValue)
            txQuery = txQuery.Where(t => t.CreatedAt <= query.To.Value);

        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            var tType = query.Type.Trim().ToUpperInvariant();
            txQuery = txQuery.Where(t => t.TransactionType == tType);
        }

        var transactions = await txQuery
            .OrderBy(t => t.Seq)
            .ToListAsync();

        var rows = new List<LedgerRowDto>();
        var batchPrevAfter = new Dictionary<(Guid BatchId, Guid? LocationId), decimal>();

        for (int i = 0; i < transactions.Count; i++)
        {
            var tx = transactions[i];
            var key = (tx.BatchId, tx.LocationId);
            bool chainBreak = false;

            if (!batchPrevAfter.TryGetValue(key, out var prevAfter))
            {
                chainBreak = query.From.HasValue ? false : tx.QuantityBefore != 0m;
            }
            else
            {
                chainBreak = tx.QuantityBefore != prevAfter;
            }

            rows.Add(new LedgerRowDto
            {
                Id = tx.Id,
                Seq = tx.Seq,
                CreatedAt = tx.CreatedAt,
                TransactionType = tx.TransactionType,
                Quantity = tx.Quantity,
                QuantityBefore = tx.QuantityBefore,
                QuantityAfter = tx.QuantityAfter,
                RunningBalance = tx.QuantityAfter,
                RequestId = tx.RequestId,
                RequestNo = tx.Request?.RequestNo,
                PerformedById = tx.PerformedBy,
                PerformedByName = tx.PerformedByNavigation?.FullName ?? "",
                ChainBreak = chainBreak,
                BatchStatus = tx.Batch?.Status
            });

            batchPrevAfter[key] = tx.QuantityAfter;
        }

        var closingBalance = rows.Count > 0 ? rows.Last().QuantityAfter : openingBalance;
        var totalIn = rows.Where(r => r.TransactionType == "IN").Sum(r => r.Quantity);
        var totalOut = rows.Where(r => r.TransactionType == "OUT").Sum(r => r.Quantity);
        var totalAdj = rows.Where(r => r.TransactionType == "ADJUSTMENT").Sum(r => r.QuantityAfter - r.QuantityBefore);

        return new MaterialLedgerStatementDto
        {
            MaterialId = mat.Id,
            MaterialCode = mat.MaterialCode,
            MaterialName = mat.Name,
            UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
            From = query.From,
            To = query.To,
            OpeningBalance = openingBalance,
            ClosingBalance = closingBalance,
            TotalIn = totalIn,
            TotalOut = totalOut,
            TotalAdjustment = totalAdj,
            Rows = rows
        };
    }

    public async Task<GlobalTransactionResultDto> GetGlobalTransactionsAsync(GlobalTransactionFilterParams filter)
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

        if (filter.MaterialId.HasValue)
            query = query.Where(t => t.MaterialId == filter.MaterialId.Value);

        if (filter.CategoryId.HasValue)
            query = query.Where(t => t.Material.CategoryId == filter.CategoryId.Value);

        if (!string.IsNullOrWhiteSpace(filter.Type))
        {
            var tType = filter.Type.Trim().ToUpperInvariant();
            query = query.Where(t => t.TransactionType == tType);
        }

        if (filter.From.HasValue)
            query = query.Where(t => t.CreatedAt >= filter.From.Value);

        if (filter.To.HasValue)
            query = query.Where(t => t.CreatedAt <= filter.To.Value);

        if (!string.IsNullOrWhiteSpace(filter.RequestNo))
        {
            var reqNo = filter.RequestNo.Trim().ToUpperInvariant();
            query = query.Where(t => t.Request != null && t.Request.RequestNo.ToUpper().Contains(reqNo));
        }

        if (filter.PerformedBy.HasValue)
            query = query.Where(t => t.PerformedBy == filter.PerformedBy.Value);

        var totalCount = await query.CountAsync();

        // Unit totals
        var unitTotals = await query
            .GroupBy(t => t.Material.Unit.Abbreviation)
            .Select(g => new UnitTotalDto
            {
                UnitAbbreviation = g.Key,
                TotalIn = g.Where(x => x.TransactionType == "IN").Sum(x => x.Quantity),
                TotalOut = g.Where(x => x.TransactionType == "OUT").Sum(x => x.Quantity),
                TotalAdjustment = g.Where(x => x.TransactionType == "ADJUSTMENT").Sum(x => x.QuantityAfter - x.QuantityBefore)
            })
            .ToListAsync();

        var inCount = await query.CountAsync(t => t.TransactionType == "IN");
        var outCount = await query.CountAsync(t => t.TransactionType == "OUT");
        var adjCount = await query.CountAsync(t => t.TransactionType == "ADJUSTMENT");

        var pagedItems = await query
            .OrderByDescending(t => t.Seq)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(t => new GlobalTransactionDto
            {
                Id = t.Id,
                Seq = t.Seq,
                CreatedAt = t.CreatedAt,
                MaterialId = t.MaterialId,
                MaterialCode = t.Material.MaterialCode,
                MaterialName = t.Material.Name,
                CategoryName = t.Material.Category.Name,
                UnitAbbreviation = t.Material.Unit.Abbreviation,
                TransactionType = t.TransactionType,
                Quantity = t.Quantity,
                QuantityBefore = t.QuantityBefore,
                QuantityAfter = t.QuantityAfter,
                RequestId = t.RequestId,
                RequestNo = t.Request != null ? t.Request.RequestNo : null,
                PerformedById = t.PerformedBy,
                PerformedByName = t.PerformedByNavigation.FullName
            })
            .ToListAsync();

        return new GlobalTransactionResultDto
        {
            Items = pagedItems,
            TotalCount = totalCount,
            Page = filter.Page,
            PageSize = filter.PageSize,
            InCount = inCount,
            OutCount = outCount,
            AdjustmentCount = adjCount,
            UnitTotals = unitTotals
        };
    }

    public async Task<ReconcileResultDto> ReconcileInventoryAsync(Guid adminUserId, string? clientIp)
    {
        // 1. Fetch materials, per-(batch,location) stock rows, and all transactions ordered by seq
        var materials = await _db.Materials
            .AsNoTracking()
            .Include(m => m.Unit)
            .Include(m => m.StockRows)
            .ToListAsync();

        var allTransactions = await _db.InventoryTransactions
            .AsNoTracking()
            .OrderBy(t => t.Seq)
            .ToListAsync();

        // Group transactions by (BatchId, LocationId) for per-row ledger continuity checks
        var txByBatchLoc = allTransactions
            .GroupBy(t => (t.BatchId, t.LocationId))
            .ToDictionary(g => g.Key, g => g.OrderBy(t => t.Seq).ToList());

        // Group transactions by MaterialId for material-level balance check
        var txByMaterial = allTransactions
            .GroupBy(t => t.MaterialId)
            .ToDictionary(g => g.Key, g => g.ToList());

        // Group ACTIVE allocations for reservation consistency checks
        var activeAllocations = await _db.RequestItemBatchAllocations
            .AsNoTracking()
            .Where(a => a.Status == "ACTIVE")
            .ToListAsync();

        var activePoAllocations = await _db.ProductionOrderBatchAllocations
            .AsNoTracking()
            .Where(a => a.Status == "ACTIVE")
            .ToListAsync();

        var activeAllocByStockId = activeAllocations
            .Where(a => a.StockId.HasValue)
            .Select(a => new { StockId = a.StockId!.Value, a.Quantity })
            .Concat(activePoAllocations
                .Where(a => a.StockId.HasValue)
                .Select(a => new { StockId = a.StockId!.Value, a.Quantity }))
            .GroupBy(a => a.StockId)
            .ToDictionary(g => g.Key, g => g.Sum(a => a.Quantity));

        var problems = new List<ReconcileProblemDto>();

        foreach (var mat in materials)
        {
            txByMaterial.TryGetValue(mat.Id, out var matTxs);
            matTxs ??= new List<InventoryTransaction>();

            // --- Material-level balance: SUM(stock_rows) must equal ledger balance ---
            var stockTotal = mat.StockRows.Sum(r => r.Quantity);

            decimal ledgerBalance = 0m;
            foreach (var t in matTxs)
            {
                if (t.TransactionType == "IN")
                    ledgerBalance += t.Quantity;
                else if (t.TransactionType == "OUT")
                    ledgerBalance -= t.Quantity;
                else if (t.TransactionType == "WASTAGE")
                    ledgerBalance -= t.Quantity;
                else if (t.TransactionType == "ADJUSTMENT")
                    ledgerBalance += (t.QuantityAfter - t.QuantityBefore);
            }

            var diff = stockTotal - ledgerBalance;

            // Missing stock rows when transactions exist
            if (!mat.StockRows.Any() && matTxs.Count > 0)
            {
                problems.Add(new ReconcileProblemDto
                {
                    MaterialId = mat.Id,
                    MaterialCode = mat.MaterialCode,
                    MaterialName = mat.Name,
                    UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                    StockQuantity = 0m,
                    LedgerBalance = ledgerBalance,
                    Difference = -ledgerBalance,
                    ProblemType = "MISSING_STOCK_ROW",
                    Description = "Material has ledger transactions but no inventory_stock rows."
                });
            }

            // Stock rows exist with non-zero total but NO ledger rows
            if (mat.StockRows.Any() && stockTotal != 0m && matTxs.Count == 0)
            {
                problems.Add(new ReconcileProblemDto
                {
                    MaterialId = mat.Id,
                    MaterialCode = mat.MaterialCode,
                    MaterialName = mat.Name,
                    UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                    StockQuantity = stockTotal,
                    LedgerBalance = 0m,
                    Difference = stockTotal,
                    ProblemType = "ORPHAN_STOCK_ROW",
                    Description = "inventory_stock has positive balance but no transactions exist in the ledger."
                });
            }

            // Negative stock
            if (stockTotal < 0m)
            {
                problems.Add(new ReconcileProblemDto
                {
                    MaterialId = mat.Id,
                    MaterialCode = mat.MaterialCode,
                    MaterialName = mat.Name,
                    UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                    StockQuantity = stockTotal,
                    LedgerBalance = ledgerBalance,
                    Difference = diff,
                    ProblemType = "NEGATIVE_STOCK",
                    Description = $"Negative stock balance detected: {stockTotal}."
                });
            }

            // Balance mismatch (stock SUM vs ledger sum)
            if (mat.StockRows.Any() && stockTotal != ledgerBalance)
            {
                problems.Add(new ReconcileProblemDto
                {
                    MaterialId = mat.Id,
                    MaterialCode = mat.MaterialCode,
                    MaterialName = mat.Name,
                    UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                    StockQuantity = stockTotal,
                    LedgerBalance = ledgerBalance,
                    Difference = diff,
                    ProblemType = "BALANCE_MISMATCH",
                    Description = $"Stock total ({stockTotal}) does not match ledger balance ({ledgerBalance}). Difference: {diff}."
                });
            }

            // --- Per-batch stock vs ledger sum check ---
            foreach (var stockRow in mat.StockRows)
            {
                var key = (stockRow.BatchId, stockRow.LocationId);
                decimal batchLedgerSum = 0m;
                if (txByBatchLoc.TryGetValue(key, out var bTxs))
                {
                    foreach (var t in bTxs)
                    {
                        if (t.TransactionType == "IN")
                            batchLedgerSum += t.Quantity;
                        else if (t.TransactionType == "OUT" || t.TransactionType == "WASTAGE")
                            batchLedgerSum -= t.Quantity;
                        else if (t.TransactionType == "ADJUSTMENT")
                            batchLedgerSum += (t.QuantityAfter - t.QuantityBefore);
                    }
                }

                if (stockRow.Quantity != batchLedgerSum)
                {
                    var batchDiff = stockRow.Quantity - batchLedgerSum;
                    problems.Add(new ReconcileProblemDto
                    {
                        MaterialId = mat.Id,
                        MaterialCode = mat.MaterialCode,
                        MaterialName = mat.Name,
                        UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                        StockQuantity = stockRow.Quantity,
                        LedgerBalance = batchLedgerSum,
                        Difference = batchDiff,
                        ProblemType = "BATCH_BALANCE_MISMATCH",
                        Description = $"Batch {stockRow.Batch?.BatchNo ?? stockRow.BatchId.ToString()} (Loc {stockRow.LocationId}): stock quantity ({stockRow.Quantity}) does not match batch ledger balance ({batchLedgerSum}). Difference: {batchDiff}."
                    });
                }
            }

            // Phase B2: Check RESERVATION_EXCESS and RESERVATION_DRIFT for each stock row
            foreach (var row in mat.StockRows)
            {
                if (row.ReservedQuantity > row.Quantity)
                {
                    problems.Add(new ReconcileProblemDto
                    {
                        MaterialId = mat.Id,
                        MaterialCode = mat.MaterialCode,
                        MaterialName = mat.Name,
                        UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                        StockQuantity = row.Quantity,
                        LedgerBalance = row.ReservedQuantity,
                        Difference = row.ReservedQuantity - row.Quantity,
                        ProblemType = "RESERVATION_EXCESS",
                        Description = $"Stock row {row.Id} for Material {mat.MaterialCode} has reserved_quantity ({row.ReservedQuantity:F3}) exceeding physical quantity ({row.Quantity:F3})."
                    });
                }

                activeAllocByStockId.TryGetValue(row.Id, out var activeSum);
                if (row.ReservedQuantity != activeSum)
                {
                    problems.Add(new ReconcileProblemDto
                    {
                        MaterialId = mat.Id,
                        MaterialCode = mat.MaterialCode,
                        MaterialName = mat.Name,
                        UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                        StockQuantity = row.Quantity,
                        LedgerBalance = activeSum,
                        Difference = row.ReservedQuantity - activeSum,
                        ProblemType = "RESERVATION_DRIFT",
                        Description = $"Stock row {row.Id} for Material {mat.MaterialCode} has reserved_quantity ({row.ReservedQuantity:F3}) differing from sum of active allocations ({activeSum:F3})."
                    });
                }
            }

            // --- Per-batch ledger running-balance continuity check ---
            var matBatchKeys = matTxs
                .Select(t => (t.BatchId, t.LocationId))
                .Distinct();

            foreach (var key in matBatchKeys)
            {
                if (!txByBatchLoc.TryGetValue(key, out var bTxs) || bTxs.Count == 0)
                    continue;

                var orderedBatchTxs = bTxs.OrderBy(t => t.Seq).ToList();
                var batchNo = orderedBatchTxs[0].Batch?.BatchNo ?? key.BatchId.ToString();

                if (orderedBatchTxs[0].QuantityBefore != 0m)
                {
                    problems.Add(new ReconcileProblemDto
                    {
                        MaterialId = mat.Id,
                        MaterialCode = mat.MaterialCode,
                        MaterialName = mat.Name,
                        UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                        StockQuantity = stockTotal,
                        LedgerBalance = ledgerBalance,
                        Difference = diff,
                        ProblemType = "CHAIN_BREAK",
                        Description = $"Batch {batchNo} (Loc {key.LocationId}): initial transaction does not start from 0: QuantityBefore = {orderedBatchTxs[0].QuantityBefore}.",
                        FirstBrokenSeq = orderedBatchTxs[0].Seq
                    });
                }
                else
                {
                    for (int i = 1; i < orderedBatchTxs.Count; i++)
                    {
                        if (orderedBatchTxs[i].QuantityBefore != orderedBatchTxs[i - 1].QuantityAfter)
                        {
                            problems.Add(new ReconcileProblemDto
                            {
                                MaterialId = mat.Id,
                                MaterialCode = mat.MaterialCode,
                                MaterialName = mat.Name,
                                UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                                StockQuantity = stockTotal,
                                LedgerBalance = ledgerBalance,
                                Difference = diff,
                                ProblemType = "CHAIN_BREAK",
                                Description = $"Batch {batchNo} (Loc {key.LocationId}): ledger chain broken at seq {orderedBatchTxs[i].Seq}: Before ({orderedBatchTxs[i].QuantityBefore}) != prev After ({orderedBatchTxs[i - 1].QuantityAfter}).",
                                FirstBrokenSeq = orderedBatchTxs[i].Seq
                            });
                            break;
                        }
                    }
                }
            }
        }

        var mismatchCount = problems.Select(p => p.MaterialId).Distinct().Count();
        var status = mismatchCount == 0 ? "CLEAN" : "MISMATCHES";
        var reconciledAt = DateTime.UtcNow;

        // Write ONE audit_logs row for the reconcile run
        var auditRow = new AuditLog
        {
            Id = Guid.NewGuid(),
            Action = "INVENTORY_RECONCILE",
            EntityName = "InventoryReconciliation",
            EntityId = Guid.NewGuid(),
            UserId = adminUserId,
            IpAddress = clientIp,
            NewValues = JsonSerializer.Serialize(new
            {
                checkedMaterials = materials.Count,
                mismatchCount,
                status,
                problemCount = problems.Count
            }),
            CreatedAt = reconciledAt
        };

        _db.AuditLogs.Add(auditRow);
        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Inventory reconciliation completed by admin {AdminId}: {Status}, {Checked} materials checked, {Mismatches} mismatches found.",
            adminUserId, status, materials.Count, mismatchCount);

        return new ReconcileResultDto
        {
            CheckedMaterials = materials.Count,
            MismatchCount = mismatchCount,
            Status = status,
            ReconciledAt = reconciledAt,
            Problems = problems
        };
    }

    public async Task<List<ReconcileRunDto>> GetReconcileRunsAsync()
    {
        var runs = await _db.AuditLogs
            .AsNoTracking()
            .Include(a => a.User)
            .Where(a => a.Action == "INVENTORY_RECONCILE")
            .OrderByDescending(a => a.CreatedAt)
            .Take(20)
            .ToListAsync();

        var result = new List<ReconcileRunDto>();
        foreach (var run in runs)
        {
            int checkedMats = 0;
            int mismatches = 0;
            string status = "UNKNOWN";

            if (!string.IsNullOrEmpty(run.NewValues))
            {
                try
                {
                    using var doc = JsonDocument.Parse(run.NewValues);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("checkedMaterials", out var cm))
                        checkedMats = cm.GetInt32();
                    if (root.TryGetProperty("mismatchCount", out var mc))
                        mismatches = mc.GetInt32();
                    if (root.TryGetProperty("status", out var st))
                        status = st.GetString() ?? "UNKNOWN";
                }
                catch
                {
                    // Ignore JSON parse error on legacy rows
                }
            }

            result.Add(new ReconcileRunDto
            {
                Id = run.Id,
                RunAt = run.CreatedAt,
                RunBy = run.User?.FullName ?? run.User?.Username ?? "Admin",
                Status = status,
                CheckedMaterials = checkedMats,
                MismatchCount = mismatches
            });
        }

        return result;
    }

    public async Task<List<MaterialBatchDto>> GetMaterialBatchesAsync(Guid materialId)
    {
        var mat = await _db.Materials
            .AsNoTracking()
            .Include(m => m.Unit)
            .FirstOrDefaultAsync(m => m.Id == materialId)
            ?? throw new KeyNotFoundException($"Material {materialId} not found.");

        var batches = await _db.MaterialBatches
            .AsNoTracking()
            .Include(b => b.SourceRequest)
            .Include(b => b.StockRows)
            .Where(b => b.MaterialId == materialId)
            .OrderBy(b => b.ExpiryDate ?? DateTime.MaxValue)
            .ThenBy(b => b.CreatedAt)
            .ToListAsync();

        var locationIds = batches.SelectMany(b => b.StockRows).Select(s => s.LocationId).Where(l => l.HasValue).Select(l => l!.Value).Distinct().ToList();
        var locations = await _db.StorageLocations
            .AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id);

        return batches.Select(b =>
        {
            var primaryStock = b.StockRows.FirstOrDefault();
            StorageLocation? loc = null;
            if (primaryStock?.LocationId.HasValue == true)
            {
                locations.TryGetValue(primaryStock.LocationId.Value, out loc);
            }

            return new MaterialBatchDto
            {
                Id = b.Id,
                MaterialId = b.MaterialId,
                MaterialCode = mat.MaterialCode,
                MaterialName = mat.Name,
                UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                BatchNo = b.BatchNo,
                SupplierBatchRef = b.SupplierBatchRef,
                Status = b.Status,
                ManufacturedDate = b.ManufacturedDate,
                ExpiryDate = b.ExpiryDate,
                QuantityOnHand = b.StockRows.Sum(s => s.Quantity),
                ReservedQuantity = b.StockRows.Sum(s => s.ReservedQuantity),
                AvailableQuantity = b.StockRows.Sum(s => s.Quantity - s.ReservedQuantity),
                StorageLocationId = primaryStock?.LocationId,
                StorageLocationName = loc?.Name,
                StorageLocationCode = loc?.Code,
                SourceRequestId = b.SourceRequestId,
                SourceRequestNo = b.SourceRequest?.RequestNo,
                CreatedAt = b.CreatedAt
            };
        }).ToList();
    }

    public async Task<List<MaterialBatchDto>> GetExpiredBatchesAsync()
    {
        var expiredBatches = await _db.MaterialBatches
            .AsNoTracking()
            .Include(b => b.Material)
                .ThenInclude(m => m.Unit)
            .Include(b => b.SourceRequest)
            .Include(b => b.StockRows)
            .Where(b => b.Status == "EXPIRED" || (b.ExpiryDate != null && b.ExpiryDate < DateTime.UtcNow && b.Status != "DISPOSED" && b.Status != "DEPLETED"))
            .OrderBy(b => b.ExpiryDate)
            .ToListAsync();

        var locationIds = expiredBatches.SelectMany(b => b.StockRows).Select(s => s.LocationId).Where(l => l.HasValue).Select(l => l!.Value).Distinct().ToList();
        var locations = await _db.StorageLocations
            .AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id);

        return expiredBatches.Select(b =>
        {
            var primaryStock = b.StockRows.FirstOrDefault();
            StorageLocation? loc = null;
            if (primaryStock?.LocationId.HasValue == true)
            {
                locations.TryGetValue(primaryStock.LocationId.Value, out loc);
            }

            return new MaterialBatchDto
            {
                Id = b.Id,
                MaterialId = b.MaterialId,
                MaterialCode = b.Material?.MaterialCode ?? "",
                MaterialName = b.Material?.Name ?? "",
                UnitAbbreviation = b.Material?.Unit?.Abbreviation ?? "",
                BatchNo = b.BatchNo,
                SupplierBatchRef = b.SupplierBatchRef,
                Status = b.Status,
                ManufacturedDate = b.ManufacturedDate,
                ExpiryDate = b.ExpiryDate,
                QuantityOnHand = b.StockRows.Sum(s => s.Quantity),
                ReservedQuantity = b.StockRows.Sum(s => s.ReservedQuantity),
                AvailableQuantity = b.StockRows.Sum(s => s.Quantity - s.ReservedQuantity),
                StorageLocationId = primaryStock?.LocationId,
                StorageLocationName = loc?.Name,
                StorageLocationCode = loc?.Code,
                SourceRequestId = b.SourceRequestId,
                SourceRequestNo = b.SourceRequest?.RequestNo,
                CreatedAt = b.CreatedAt
            };
        }).Where(b => b.QuantityOnHand > 0).ToList();
    }

    public async Task<List<MaterialBatchDto>> GetExpiringBatchesAsync(int days = 7)
    {
        var now = DateTime.UtcNow;
        var threshold = now.AddDays(days);

        var expiringBatches = await _db.MaterialBatches
            .AsNoTracking()
            .Include(b => b.Material)
                .ThenInclude(m => m.Unit)
            .Include(b => b.SourceRequest)
            .Include(b => b.StockRows)
            .Where(b => (b.Status == "AVAILABLE" || b.Status == "LEGACY") &&
                        b.ExpiryDate != null &&
                        b.ExpiryDate >= now &&
                        b.ExpiryDate <= threshold)
            .OrderBy(b => b.ExpiryDate)
            .ToListAsync();

        var locationIds = expiringBatches.SelectMany(b => b.StockRows).Select(s => s.LocationId).Where(l => l.HasValue).Select(l => l!.Value).Distinct().ToList();
        var locations = await _db.StorageLocations
            .AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id);

        return expiringBatches.Select(b =>
        {
            var primaryStock = b.StockRows.FirstOrDefault();
            StorageLocation? loc = null;
            if (primaryStock?.LocationId.HasValue == true)
            {
                locations.TryGetValue(primaryStock.LocationId.Value, out loc);
            }

            return new MaterialBatchDto
            {
                Id = b.Id,
                MaterialId = b.MaterialId,
                MaterialCode = b.Material?.MaterialCode ?? "",
                MaterialName = b.Material?.Name ?? "",
                UnitAbbreviation = b.Material?.Unit?.Abbreviation ?? "",
                BatchNo = b.BatchNo,
                SupplierBatchRef = b.SupplierBatchRef,
                Status = b.Status,
                ManufacturedDate = b.ManufacturedDate,
                ExpiryDate = b.ExpiryDate,
                QuantityOnHand = b.StockRows.Sum(s => s.Quantity),
                ReservedQuantity = b.StockRows.Sum(s => s.ReservedQuantity),
                AvailableQuantity = b.StockRows.Sum(s => s.Quantity - s.ReservedQuantity),
                StorageLocationId = primaryStock?.LocationId,
                StorageLocationName = loc?.Name,
                StorageLocationCode = loc?.Code,
                SourceRequestId = b.SourceRequestId,
                SourceRequestNo = b.SourceRequest?.RequestNo,
                CreatedAt = b.CreatedAt
            };
        }).Where(b => b.QuantityOnHand > 0).ToList();
    }

    public async Task<MaterialBatchDto> ReleaseBatchAsync(Guid batchId, Guid managerId, string? clientIp)
    {
        var batch = await _db.MaterialBatches
            .Include(b => b.Material)
                .ThenInclude(m => m.Unit)
            .Include(b => b.StockRows)
            .Include(b => b.SourceRequest)
            .FirstOrDefaultAsync(b => b.Id == batchId)
            ?? throw new KeyNotFoundException($"Batch with ID '{batchId}' not found.");

        if (batch.Status != "QUARANTINE")
        {
            throw new InvalidOperationException($"Only batches in QUARANTINE status can be released. Current status: '{batch.Status}'.");
        }

        var oldStatus = batch.Status;
        batch.Status = "AVAILABLE";
        batch.UpdatedAt = DateTime.UtcNow;

        _db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            Action = "BATCH_RELEASE",
            EntityName = "MaterialBatch",
            EntityId = batch.Id,
            UserId = managerId,
            IpAddress = clientIp,
            OldValues = System.Text.Json.JsonSerializer.Serialize(new { status = oldStatus }),
            NewValues = System.Text.Json.JsonSerializer.Serialize(new { status = "AVAILABLE" }),
            CreatedAt = batch.UpdatedAt
        });

        _db.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = managerId,
            Title = "Batch Released from Quarantine",
            Message = $"Batch {batch.BatchNo} for '{batch.Material?.Name}' was released from QUARANTINE and is now AVAILABLE.",
            NotificationType = "BATCH_STATUS",
            IsRead = false,
            CreatedAt = batch.UpdatedAt
        });

        await _db.SaveChangesAsync();

        var primaryStock = batch.StockRows.FirstOrDefault();
        StorageLocation? loc = null;
        if (primaryStock?.LocationId.HasValue == true)
        {
            loc = await _db.StorageLocations.FirstOrDefaultAsync(l => l.Id == primaryStock.LocationId.Value);
        }

        return new MaterialBatchDto
        {
            Id = batch.Id,
            MaterialId = batch.MaterialId,
            MaterialCode = batch.Material?.MaterialCode ?? "",
            MaterialName = batch.Material?.Name ?? "",
            UnitAbbreviation = batch.Material?.Unit?.Abbreviation ?? "",
            BatchNo = batch.BatchNo,
            SupplierBatchRef = batch.SupplierBatchRef,
            Status = batch.Status,
            ManufacturedDate = batch.ManufacturedDate,
            ExpiryDate = batch.ExpiryDate,
            QuantityOnHand = batch.StockRows.Sum(s => s.Quantity),
            StorageLocationId = primaryStock?.LocationId,
            StorageLocationName = loc?.Name,
            StorageLocationCode = loc?.Code,
            SourceRequestId = batch.SourceRequestId,
            SourceRequestNo = batch.SourceRequest?.RequestNo,
            CreatedAt = batch.CreatedAt
        };
    }

    public async Task<MaterialBatchDto> DisposeBatchAsync(Guid batchId, decimal quantity, string reason, Guid managerId, string? clientIp)
    {
        if (quantity <= 0)
        {
            throw new ArgumentException("Disposal quantity must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("Disposal reason is required.");
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var batch = await _db.MaterialBatches
                .Include(b => b.Material)
                    .ThenInclude(m => m.Unit)
                .Include(b => b.StockRows)
                .Include(b => b.SourceRequest)
                .FirstOrDefaultAsync(b => b.Id == batchId)
                ?? throw new KeyNotFoundException($"Batch with ID '{batchId}' not found.");

            var currentBatchStock = batch.StockRows.Sum(s => s.Quantity);
            if (quantity > currentBatchStock)
            {
                throw new InvalidOperationException($"Cannot dispose {quantity}: batch only has {currentBatchStock} in stock.");
            }

            var now = DateTime.UtcNow;

            // Total material stock before across all batches
            var stockBefore = await _db.InventoryStocks
                .Where(s => s.MaterialId == batch.MaterialId)
                .SumAsync(s => s.Quantity);

            decimal runningStock = stockBefore;
            decimal remainingToDispose = quantity;

            foreach (var stockRow in batch.StockRows.Where(s => s.Quantity > 0).OrderBy(s => s.Id))
            {
                if (remainingToDispose <= 0) break;

                var deduct = Math.Min(stockRow.Quantity, remainingToDispose);
                decimal batchStockBefore = stockRow.Quantity;
                stockRow.Quantity -= deduct;
                stockRow.UpdatedAt = now;
                decimal batchStockAfter = stockRow.Quantity;
                remainingToDispose -= deduct;

                // Write InventoryTransaction with type WASTAGE (per-batch before and after)
                var wastageTx = new InventoryTransaction
                {
                    Id = Guid.NewGuid(),
                    MaterialId = batch.MaterialId,
                    BatchId = batch.Id,
                    LocationId = stockRow.LocationId,
                    TransactionType = "WASTAGE",
                    Quantity = deduct,
                    QuantityBefore = batchStockBefore,
                    QuantityAfter = batchStockAfter,
                    PerformedBy = managerId,
                    CreatedAt = now
                };
                _db.InventoryTransactions.Add(wastageTx);
            }

            // Check if all stock in batch is now 0
            if (batch.StockRows.Sum(s => s.Quantity) == 0)
            {
                batch.Status = "DISPOSED";
            }
            batch.UpdatedAt = now;

            _db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                Action = "BATCH_DISPOSE",
                EntityName = "MaterialBatch",
                EntityId = batch.Id,
                UserId = managerId,
                IpAddress = clientIp,
                NewValues = System.Text.Json.JsonSerializer.Serialize(new { disposedQuantity = quantity, batchNo = batch.BatchNo, reason }),
                CreatedAt = now
            });

            _db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = managerId,
                Title = "Batch Disposed (Wastage)",
                Message = $"Disposed {quantity} from batch {batch.BatchNo} of '{batch.Material?.Name}'. Reason: {reason}",
                NotificationType = "BATCH_DISPOSAL",
                IsRead = false,
                CreatedAt = now
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            var primaryStock = batch.StockRows.FirstOrDefault();
            StorageLocation? loc = null;
            if (primaryStock?.LocationId.HasValue == true)
            {
                loc = await _db.StorageLocations.FirstOrDefaultAsync(l => l.Id == primaryStock.LocationId.Value);
            }

            return new MaterialBatchDto
            {
                Id = batch.Id,
                MaterialId = batch.MaterialId,
                MaterialCode = batch.Material?.MaterialCode ?? "",
                MaterialName = batch.Material?.Name ?? "",
                UnitAbbreviation = batch.Material?.Unit?.Abbreviation ?? "",
                BatchNo = batch.BatchNo,
                SupplierBatchRef = batch.SupplierBatchRef,
                Status = batch.Status,
                ManufacturedDate = batch.ManufacturedDate,
                ExpiryDate = batch.ExpiryDate,
                QuantityOnHand = batch.StockRows.Sum(s => s.Quantity),
                StorageLocationId = primaryStock?.LocationId,
                StorageLocationName = loc?.Name,
                StorageLocationCode = loc?.Code,
                SourceRequestId = batch.SourceRequestId,
                SourceRequestNo = batch.SourceRequest?.RequestNo,
                CreatedAt = batch.CreatedAt
            };
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }
}
