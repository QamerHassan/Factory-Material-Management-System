using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

// Disable parallel test execution across classes to prevent database deadlocks on the shared PostgreSQL database
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace FactoryMms.Tests.Integration;

public static class TestStartup
{
    [ModuleInitializer]
    public static void Initialize()
    {
        var dbPassword = ResolveDbPassword();

        Environment.SetEnvironmentVariable("TEST_RUN", "true");
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        Environment.SetEnvironmentVariable("DB_NAME", "FactoryManagementSystem_Test");
        Environment.SetEnvironmentVariable("DB_PASSWORD", dbPassword);
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection",
            $"Host=localhost;Port=5432;Database=FactoryManagementSystem_Test;Username=postgres;Password={dbPassword}");
        Environment.SetEnvironmentVariable("JWT_SECRET", "super_secret_jwt_key_factory_material_tracking_system_2026_secure!");
        Environment.SetEnvironmentVariable("SWAGGER_ENABLED", "true");

        // ── SAFETY GUARD ──────────────────────────────────────────────────────────
        // Abort the test run immediately if the resolved DB_NAME is the production
        // database. This prevents any test from ever touching FactoryManagementSystem.
        var resolvedDb = Environment.GetEnvironmentVariable("DB_NAME") ?? string.Empty;
        if (resolvedDb.Equals("FactoryManagementSystem", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "SAFETY GUARD: dotnet test is pointed at the production database " +
                $"'FactoryManagementSystem' (DB_NAME='{resolvedDb}'). " +
                "Test run aborted. DB_NAME must be 'FactoryManagementSystem_Test'.");
        }

        var connStr = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection") ?? string.Empty;
        var match = Regex.Match(connStr, @"Database=([^;]+)", RegexOptions.IgnoreCase);
        if (match.Success && match.Groups[1].Value.Trim().Equals("FactoryManagementSystem", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "SAFETY GUARD: dotnet test connection string points to production database " +
                $"'FactoryManagementSystem'. ConnectionStrings__DefaultConnection='{connStr}'. " +
                "Test run aborted. Database must be 'FactoryManagementSystem_Test'.");
        }
    }

    private static string ResolveDbPassword()
    {
        var password = Environment.GetEnvironmentVariable("DB_PASSWORD");
        if (!string.IsNullOrWhiteSpace(password))
            return password;

        var searchDir = new DirectoryInfo(AppContext.BaseDirectory);
        while (searchDir != null)
        {
            var envFiles = new[] { ".env.test", ".env" };
            foreach (var envName in envFiles)
            {
                var candidate = Path.Combine(searchDir.FullName, envName);
                if (File.Exists(candidate))
                {
                    foreach (var line in File.ReadAllLines(candidate))
                    {
                        var trimmed = line.Trim();
                        if (trimmed.StartsWith("#") || string.IsNullOrWhiteSpace(trimmed)) continue;
                        if (trimmed.StartsWith("DB_PASSWORD=", StringComparison.OrdinalIgnoreCase))
                        {
                            var val = trimmed.Substring("DB_PASSWORD=".Length).Trim().Trim('"').Trim('\'');
                            if (!string.IsNullOrWhiteSpace(val))
                            {
                                Environment.SetEnvironmentVariable("DB_PASSWORD", val);
                                return val;
                            }
                        }
                    }
                }
            }
            searchDir = searchDir.Parent;
        }

        throw new InvalidOperationException(
            "FATAL: Database password is not configured! Please set the 'DB_PASSWORD' environment variable " +
            "or provide it in a gitignored '.env.test' file before running integration tests.");
    }
}
