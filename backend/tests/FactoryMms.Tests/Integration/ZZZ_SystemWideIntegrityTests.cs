using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FactoryMms.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FactoryMms.Tests.Integration;

/// <summary>
/// System-wide ledger integrity checks that run AFTER all other test classes
/// (filename prefix ZZZ_ ensures it sorts last in xUnit's sequential execution).
///
/// Two invariants are asserted across EVERY batch in the database, including
/// LEGACY batches and any batch created by any other test class:
///
///   1. CHAIN_CONTINUITY — for every inventory_transactions row, quantity_before
///      must equal the quantity_after of the immediately preceding row in the same
///      material+batch (ordered by seq). The first row of each batch is exempt
///      (prev_after IS NULL), but its quantity_before must be >= 0.
///
///   2. BATCH_BALANCE — the sum of ledger entries for each batch must equal the
///      inventory_stock.quantity for that batch (tolerance 0.0005 to handle rounding).
///
/// These pass on a freshly created test DB and on a second run because:
///   - Every test that inserts raw inventory_transactions uses an isolated material
///     and writes consistent quantity_before values.
///   - The service layer (gate workflow, adjustments) always writes correct chains.
/// </summary>
public class ZZZ_SystemWideIntegrityTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ZZZ_SystemWideIntegrityTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("JWT_SECRET",
            "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");
        _factory = factory;
    }

    // ── 1. Chain continuity: ALL batches, including LEGACY ──────────────────────
    [Fact]
    public async Task SystemWide_ChainContinuity_AllBatches_NoChainBreak()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Pull every row ordered by (material_id, batch_id, seq) so we can compute
        // the expected quantity_before from the previous row within each batch.
        var rows = await db.InventoryTransactions
            .AsNoTracking()
            .OrderBy(t => t.MaterialId)
            .ThenBy(t => t.BatchId)
            .ThenBy(t => t.Seq)
            .Select(t => new
            {
                t.Id,
                t.MaterialId,
                t.BatchId,
                t.Seq,
                t.QuantityBefore,
                t.QuantityAfter,
                t.TransactionType
            })
            .ToListAsync();

        var violations = new List<string>();

        decimal? prevAfter   = null;
        Guid?    prevBatchId = null;
        Guid?    prevMatId   = null;

        foreach (var row in rows)
        {
            var isNewBatch = row.MaterialId != prevMatId || row.BatchId != prevBatchId;

            if (isNewBatch)
            {
                // First row of a batch: quantity_before must be >= 0 (no chain-to-previous constraint)
                if (row.QuantityBefore < 0)
                {
                    violations.Add(
                        $"Batch {row.BatchId} seq={row.Seq}: first row quantity_before={row.QuantityBefore} is negative");
                }
            }
            else
            {
                // Continuation row: quantity_before must match prev quantity_after
                if (prevAfter.HasValue &&
                    Math.Abs(row.QuantityBefore - prevAfter.Value) > 0.0005m)
                {
                    violations.Add(
                        $"Batch {row.BatchId} seq={row.Seq}: quantity_before={row.QuantityBefore} " +
                        $"!= prev quantity_after={prevAfter.Value} (diff={row.QuantityBefore - prevAfter.Value})");
                }
            }

            prevAfter   = row.QuantityAfter;
            prevBatchId = row.BatchId;
            prevMatId   = row.MaterialId;
        }

        violations.Should().BeEmpty(
            $"Found {violations.Count} chain-break(s) across all batches (LEGACY included):\n" +
            string.Join("\n", violations.Take(20)));
    }

    // ── 2. Per-batch balance: ledger sum == inventory_stock.quantity ─────────────
    [Fact]
    public async Task SystemWide_PerBatchBalance_LedgerMatchesStock()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Compute ledger sum per (material_id, batch_id)
        var ledger = await db.InventoryTransactions
            .AsNoTracking()
            .GroupBy(t => new { t.MaterialId, t.BatchId })
            .Select(g => new
            {
                g.Key.MaterialId,
                g.Key.BatchId,
                LedgerQty = g.Sum(t =>
                    t.TransactionType == "IN"         ?  t.Quantity :
                    t.TransactionType == "OUT"        ? -t.Quantity :
                    t.TransactionType == "WASTAGE"    ? -t.Quantity :
                    t.TransactionType == "ADJUSTMENT" ? (t.QuantityAfter - t.QuantityBefore) :
                    0m)
            })
            .ToListAsync();

        var stocks = await db.InventoryStocks
            .AsNoTracking()
            .Select(s => new { s.MaterialId, s.BatchId, s.Quantity })
            .ToListAsync();

        var violations = new List<string>();

        foreach (var stock in stocks)
        {
            var entry = ledger.FirstOrDefault(
                l => l.MaterialId == stock.MaterialId && l.BatchId == stock.BatchId);
            var ledgerQty = entry?.LedgerQty ?? 0m;
            var diff = Math.Abs(stock.Quantity - ledgerQty);
            if (diff > 0.0005m)
            {
                violations.Add(
                    $"MaterialId={stock.MaterialId} BatchId={stock.BatchId}: " +
                    $"stock={stock.Quantity} ledger={ledgerQty} diff={diff}");
            }
        }

        violations.Should().BeEmpty(
            $"Found {violations.Count} per-batch balance mismatch(es):\n" +
            string.Join("\n", violations.Take(20)));
    }
}
