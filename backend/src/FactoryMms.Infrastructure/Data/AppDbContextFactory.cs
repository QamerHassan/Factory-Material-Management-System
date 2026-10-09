using System;
using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FactoryMms.Infrastructure.Data;

public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var searchDir = new DirectoryInfo(Directory.GetCurrentDirectory());
        string? envPath = null;
        while (searchDir != null)
        {
            var candidates = new[] { ".env.test", Path.Combine("backend", ".env.test"), ".env", Path.Combine("backend", ".env") };
            foreach (var c in candidates)
            {
                var p = Path.Combine(searchDir.FullName, c);
                if (File.Exists(p))
                {
                    envPath = p;
                    break;
                }
            }
            if (envPath != null) break;
            searchDir = searchDir.Parent;
        }

        if (!string.IsNullOrEmpty(envPath) && File.Exists(envPath))
        {
            DotNetEnv.Env.Load(envPath, new DotNetEnv.LoadOptions(clobberExistingVars: true));
        }

        var host = Environment.GetEnvironmentVariable("DB_HOST") ?? "localhost";
        var port = Environment.GetEnvironmentVariable("DB_PORT") ?? "5432";
        var db = Environment.GetEnvironmentVariable("DB_NAME") ?? "FactoryManagementSystem";
        var user = Environment.GetEnvironmentVariable("DB_USER") ?? "postgres";
        var password = Environment.GetEnvironmentVariable("DB_PASSWORD");

        if (string.IsNullOrWhiteSpace(password))
        {
            var searchBase = new DirectoryInfo(AppContext.BaseDirectory);
            while (searchBase != null)
            {
                foreach (var c in new[] { ".env.test", Path.Combine("backend", ".env.test"), ".env", Path.Combine("backend", ".env") })
                {
                    var p = Path.Combine(searchBase.FullName, c);
                    if (File.Exists(p))
                    {
                        foreach (var line in File.ReadAllLines(p))
                        {
                            var trimmed = line.Trim();
                            if (trimmed.StartsWith("DB_PASSWORD=", StringComparison.OrdinalIgnoreCase))
                            {
                                password = trimmed.Substring("DB_PASSWORD=".Length).Trim().Trim('"').Trim('\'');
                                break;
                            }
                        }
                        if (!string.IsNullOrWhiteSpace(password)) break;
                    }
                }
                if (!string.IsNullOrWhiteSpace(password)) break;
                searchBase = searchBase.Parent;
            }
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "FATAL: Database password is not configured! Please set the 'DB_PASSWORD' environment variable " +
                "or provide it in a gitignored '.env' or '.env.test' file before running EF Core migrations.");
        }

        var connectionString = $"Host={host};Port={port};Database={db};Username={user};Password={password}";

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql(connectionString, b => b.MigrationsAssembly("FactoryMms.Infrastructure"));

        return new AppDbContext(optionsBuilder.Options);
    }
}
