using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public record DbHealthReport(bool Connected, string Database, int TableCount, List<string> ExistingTables, List<string> MissingTables);

public interface IDbHealthService
{
    Task<DbHealthReport> CheckHealthAsync();
    Task VerifyStartupDatabaseAsync();
}

public class DbHealthService : IDbHealthService
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<DbHealthService> _logger;

    public static readonly string[] RequiredTables = new[]
    {
        "approval_history",
        "audit_logs",
        "drivers",
        "gate_transactions",
        "inspections",
        "inventory_stock",
        "inventory_transactions",
        "material_categories",
        "material_requests",
        "materials",
        "notifications",
        "permissions",
        "qr_codes",
        "request_items",
        "role_permissions",
        "roles",
        "suppliers",
        "units",
        "user_roles",
        "users",
        "vehicles"
    };

    public DbHealthService(AppDbContext dbContext, ILogger<DbHealthService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<DbHealthReport> CheckHealthAsync()
    {
        try
        {
            var dbName = _dbContext.Database.GetDbConnection().Database;
            var existingTables = new List<string>();

            var connection = _dbContext.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
            {
                await connection.OpenAsync();
            }

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' ORDER BY table_name;";
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        existingTables.Add(reader.GetString(0));
                    }
                }
            }

            var missingTables = RequiredTables.Where(rt => !existingTables.Contains(rt, StringComparer.OrdinalIgnoreCase)).ToList();

            return new DbHealthReport(
                Connected: true,
                Database: dbName,
                TableCount: existingTables.Count,
                ExistingTables: existingTables,
                MissingTables: missingTables
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to database during health check");
            return new DbHealthReport(
                Connected: false,
                Database: _dbContext.Database.GetDbConnection().Database ?? "Unknown",
                TableCount: 0,
                ExistingTables: new List<string>(),
                MissingTables: RequiredTables.ToList()
            );
        }
    }

    public async Task VerifyStartupDatabaseAsync()
    {
        _logger.LogInformation("Verifying database connection and required tables on startup...");
        var report = await CheckHealthAsync();

        if (!report.Connected)
        {
            throw new InvalidOperationException($"CRITICAL: Cannot connect to PostgreSQL database '{report.Database}'. Please check database connection settings and ensure PostgreSQL is running.");
        }

        if (report.MissingTables.Any())
        {
            var missingList = string.Join(", ", report.MissingTables);
            throw new InvalidOperationException($"CRITICAL: Database schema validation failed! The following {report.MissingTables.Count} required table(s) are missing in '{report.Database}': {missingList}");
        }

        // Verify ledger immutability trigger is present and enabled.
        // tgenabled values: 'O' = always fires, 'A' = always fires (replica-safe),
        //                   'D' = disabled, 'R' = replica only, 'Q' = security barrier only.
        // Only 'O' and 'A' are acceptable.
        var connection = _dbContext.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        const string triggerName = "trg_inventory_transactions_immutable";
        using (var trgCmd = connection.CreateCommand())
        {
            trgCmd.CommandText =
                $"SELECT tgname, tgenabled::text FROM pg_trigger WHERE tgname = '{triggerName}';";
            using (var trgReader = await trgCmd.ExecuteReaderAsync())
            {
                if (!await trgReader.ReadAsync())
                {
                    var msg = $"CRITICAL INTEGRITY ERROR: Ledger immutability trigger '{triggerName}' " +
                              $"is MISSING from database '{report.Database}'. " +
                              "Apply Phase6_GateAndInventoryHardening.sql to restore it.";
                    _logger.LogError(msg);
                    throw new InvalidOperationException(msg);
                }

                var enabled = trgReader.GetString(1);
                if (enabled != "O" && enabled != "A")
                {
                    var msg = $"CRITICAL INTEGRITY ERROR: Ledger immutability trigger '{triggerName}' " +
                              $"is NOT active (tgenabled='{enabled}') in database '{report.Database}'. " +
                              "Run: ALTER TABLE inventory_transactions ENABLE TRIGGER ALL;";
                    _logger.LogError(msg);
                    throw new InvalidOperationException(msg);
                }

                _logger.LogInformation(
                    "Ledger immutability trigger '{Trigger}' verified ENABLED (tgenabled='{Enabled}').",
                    triggerName, enabled);
            }
        }

        _logger.LogInformation(
            "Database verified. Database: {Database}, Tables: {TableCount}",
            report.Database, report.TableCount);
    }
}
