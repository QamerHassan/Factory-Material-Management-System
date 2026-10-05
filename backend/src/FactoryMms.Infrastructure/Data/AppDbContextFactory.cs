using System;
using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FactoryMms.Infrastructure.Data;

public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var currentDir = Directory.GetCurrentDirectory();
        var envPath = Path.Combine(currentDir, ".env");
        if (!File.Exists(envPath))
        {
            var parentEnv = Path.Combine(currentDir, "..", ".env");
            if (File.Exists(parentEnv)) envPath = parentEnv;
            else
            {
                var backendEnv = Path.Combine(currentDir, "backend", ".env");
                if (File.Exists(backendEnv)) envPath = backendEnv;
            }
        }

        if (File.Exists(envPath))
        {
            DotNetEnv.Env.Load(envPath);
        }

        var host = Environment.GetEnvironmentVariable("DB_HOST") ?? "localhost";
        var port = Environment.GetEnvironmentVariable("DB_PORT") ?? "5432";
        var db = Environment.GetEnvironmentVariable("DB_NAME") ?? "FactoryManagementSystem";
        var user = Environment.GetEnvironmentVariable("DB_USER") ?? "postgres";
        var password = Environment.GetEnvironmentVariable("DB_PASSWORD") ?? "8ETj7@Zv";

        var connectionString = $"Host={host};Port={port};Database={db};Username={user};Password={password}";

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql(connectionString, b => b.MigrationsAssembly("FactoryMms.Infrastructure"));

        return new AppDbContext(optionsBuilder.Options);
    }
}
