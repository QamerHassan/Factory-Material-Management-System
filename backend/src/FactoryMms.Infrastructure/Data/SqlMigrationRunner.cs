using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FactoryMms.Infrastructure.Data;

/// <summary>
/// Applies raw SQL migration scripts that are too complex for EF Core model-based migrations.
/// Each script is idempotent (uses CREATE IF NOT EXISTS, DO $$...$$ guards, ON CONFLICT DO NOTHING).
/// </summary>
public class SqlMigrationRunner
{
    private readonly string _connectionString;
    private readonly ILogger<SqlMigrationRunner> _logger;

    public SqlMigrationRunner(string connectionString, ILogger<SqlMigrationRunner> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    public async Task RunPendingMigrationsAsync(string migrationsFolder)
    {
        if (!Directory.Exists(migrationsFolder))
        {
            _logger.LogDebug("SQL migrations folder not found: {Folder}", migrationsFolder);
            return;
        }

        // Ensure tracking table exists
        await EnsureMigrationTableAsync();

        var scripts = Directory.GetFiles(migrationsFolder, "*.sql");
        Array.Sort(scripts); // alphabetical / prefix-numeric order

        foreach (var scriptPath in scripts)
        {
            var scriptName = Path.GetFileName(scriptPath);
            if (await IsAlreadyAppliedAsync(scriptName)) continue;

            _logger.LogInformation("Applying SQL migration: {Script}", scriptName);
            var sql = await File.ReadAllTextAsync(scriptPath);
            await ExecuteScriptAsync(sql);
            await MarkAppliedAsync(scriptName);
            _logger.LogInformation("Migration applied: {Script}", scriptName);
        }
    }

    private async Task EnsureMigrationTableAsync()
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS public._sql_migrations (
                name       VARCHAR(255) NOT NULL PRIMARY KEY,
                applied_at TIMESTAMPTZ  NOT NULL DEFAULT now()
            );
            """;
        await ExecuteScriptAsync(sql);
    }

    private async Task<bool> IsAlreadyAppliedAsync(string name)
    {
        const string sql = "SELECT COUNT(1) FROM public._sql_migrations WHERE name = @name;";
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("name", name);
        var count = (long)(await cmd.ExecuteScalarAsync())!;
        return count > 0;
    }

    private async Task MarkAppliedAsync(string name)
    {
        const string sql = "INSERT INTO public._sql_migrations (name) VALUES (@name) ON CONFLICT DO NOTHING;";
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("name", name);
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task ExecuteScriptAsync(string sql)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.CommandTimeout = 60;
        await cmd.ExecuteNonQueryAsync();
    }
}
