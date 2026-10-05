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
            .Include(m => m.InventoryStock)
            .Where(m => m.IsActive)
            .ToListAsync();

        int lowCount = 0;
        int outCount = 0;
        int overstockCount = 0;

        foreach (var mat in activeMaterials)
        {
            var qty = mat.InventoryStock?.Quantity ?? 0m;
            var status = StockStatus.Compute(qty, mat.MinimumStock, mat.MaximumStock);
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
            .Include(m => m.InventoryStock)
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
            var qty = m.InventoryStock?.Quantity ?? 0m;
            var status = StockStatus.Compute(qty, m.MinimumStock, m.MaximumStock);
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
            .Include(m => m.InventoryStock)
            .FirstOrDefaultAsync(m => m.Id == materialId)
            ?? throw new KeyNotFoundException($"Material with ID '{materialId}' not found.");

        var qtyOnHand = mat.InventoryStock?.Quantity ?? 0m;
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
            DailyMovementCounts = dailyCounts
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
        decimal previousQtyAfter = openingBalance;

        for (int i = 0; i < transactions.Count; i++)
        {
            var tx = transactions[i];
            bool chainBreak = false;

            if (i == 0)
            {
                chainBreak = query.From.HasValue && tx.QuantityBefore != openingBalance;
            }
            else
            {
                chainBreak = tx.QuantityBefore != previousQtyAfter;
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
                ChainBreak = chainBreak
            });

            previousQtyAfter = tx.QuantityAfter;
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
        // 1. Fetch materials, inventory_stock, and transactions
        var materials = await _db.Materials
            .AsNoTracking()
            .Include(m => m.Unit)
            .Include(m => m.InventoryStock)
            .ToListAsync();

        var allTransactions = await _db.InventoryTransactions
            .AsNoTracking()
            .OrderBy(t => t.Seq)
            .ToListAsync();

        var txByMaterial = allTransactions.GroupBy(t => t.MaterialId).ToDictionary(g => g.Key, g => g.ToList());

        var problems = new List<ReconcileProblemDto>();

        foreach (var mat in materials)
        {
            var stock = mat.InventoryStock;
            txByMaterial.TryGetValue(mat.Id, out var txs);
            txs ??= new List<InventoryTransaction>();

            decimal ledgerBalance = 0m;
            foreach (var t in txs)
            {
                if (t.TransactionType == "IN")
                    ledgerBalance += t.Quantity;
                else if (t.TransactionType == "OUT")
                    ledgerBalance -= t.Quantity;
                else if (t.TransactionType == "ADJUSTMENT")
                    ledgerBalance += (t.QuantityAfter - t.QuantityBefore);
            }

            var stockQty = stock?.Quantity ?? 0m;
            var diff = stockQty - ledgerBalance;

            // Scenario: Missing stock row when transactions exist
            if (stock == null && txs.Count > 0)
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
                    Description = "Material has ledger transactions but no inventory_stock row."
                });
            }

            // Scenario: Stock row exists with non-zero quantity but NO ledger rows
            if ((stock != null && stock.Quantity != 0m) && txs.Count == 0)
            {
                problems.Add(new ReconcileProblemDto
                {
                    MaterialId = mat.Id,
                    MaterialCode = mat.MaterialCode,
                    MaterialName = mat.Name,
                    UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                    StockQuantity = stock.Quantity,
                    LedgerBalance = 0m,
                    Difference = stock.Quantity,
                    ProblemType = "ORPHAN_STOCK_ROW",
                    Description = "inventory_stock has positive balance but no transactions exist in the ledger."
                });
            }

            // Scenario: Negative stock
            if (stock != null && stock.Quantity < 0m)
            {
                problems.Add(new ReconcileProblemDto
                {
                    MaterialId = mat.Id,
                    MaterialCode = mat.MaterialCode,
                    MaterialName = mat.Name,
                    UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                    StockQuantity = stock.Quantity,
                    LedgerBalance = ledgerBalance,
                    Difference = diff,
                    ProblemType = "NEGATIVE_STOCK",
                    Description = $"Negative stock balance detected: {stock.Quantity}."
                });
            }

            // Scenario: Balance mismatch
            if (stock != null && stock.Quantity != ledgerBalance)
            {
                problems.Add(new ReconcileProblemDto
                {
                    MaterialId = mat.Id,
                    MaterialCode = mat.MaterialCode,
                    MaterialName = mat.Name,
                    UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                    StockQuantity = stock.Quantity,
                    LedgerBalance = ledgerBalance,
                    Difference = diff,
                    ProblemType = "BALANCE_MISMATCH",
                    Description = $"Stock balance ({stock.Quantity}) does not match ledger balance ({ledgerBalance}). Difference: {diff}."
                });
            }

            // Scenario: Chain break verification
            if (txs.Count > 0)
            {
                if (txs[0].QuantityBefore != 0m)
                {
                    problems.Add(new ReconcileProblemDto
                    {
                        MaterialId = mat.Id,
                        MaterialCode = mat.MaterialCode,
                        MaterialName = mat.Name,
                        UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                        StockQuantity = stockQty,
                        LedgerBalance = ledgerBalance,
                        Difference = diff,
                        ProblemType = "CHAIN_BREAK",
                        Description = $"Initial transaction does not start from 0: QuantityBefore = {txs[0].QuantityBefore}.",
                        FirstBrokenSeq = txs[0].Seq
                    });
                }
                else
                {
                    for (int i = 1; i < txs.Count; i++)
                    {
                        if (txs[i].QuantityBefore != txs[i - 1].QuantityAfter)
                        {
                            problems.Add(new ReconcileProblemDto
                            {
                                MaterialId = mat.Id,
                                MaterialCode = mat.MaterialCode,
                                MaterialName = mat.Name,
                                UnitAbbreviation = mat.Unit?.Abbreviation ?? "",
                                StockQuantity = stockQty,
                                LedgerBalance = ledgerBalance,
                                Difference = diff,
                                ProblemType = "CHAIN_BREAK",
                                Description = $"Ledger chain continuity broken at transaction seq {txs[i].Seq}: QuantityBefore ({txs[i].QuantityBefore}) != previous QuantityAfter ({txs[i - 1].QuantityAfter}).",
                                FirstBrokenSeq = txs[i].Seq
                            });
                            break; // Log first broken seq per material
                        }
                    }
                }
            }
        }

        var mismatchCount = problems.Select(p => p.MaterialId).Distinct().Count();
        var status = mismatchCount == 0 ? "CLEAN" : "MISMATCHES";
        var reconciledAt = DateTime.UtcNow;

        // Write ONE audit_logs row for the reconcile run (read-only regarding stock/ledger)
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

        _logger.LogInformation("Inventory reconciliation completed by admin {AdminId}: {Status}, {Checked} materials checked, {Mismatches} mismatches found.",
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
}
