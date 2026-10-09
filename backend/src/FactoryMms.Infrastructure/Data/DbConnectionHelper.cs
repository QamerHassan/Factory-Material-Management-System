using System;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;

namespace FactoryMms.Infrastructure.Data;

public static class DbConnectionHelper
{
    public static string BuildConnectionString(IConfiguration configuration)
    {
        var rawConnStr = configuration.GetConnectionString("DefaultConnection") 
                         ?? "Host=localhost;Port=5432;Database=FactoryManagementSystem;Username=postgres;Password=${DB_PASSWORD}";

        var password = Environment.GetEnvironmentVariable("DB_PASSWORD");
        if (string.IsNullOrWhiteSpace(password))
        {
            password = configuration["DB_PASSWORD"];
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            var searchDir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
            while (searchDir != null)
            {
                foreach (var envName in new[] { ".env.test", ".env" })
                {
                    var candidate = System.IO.Path.Combine(searchDir.FullName, envName);
                    if (System.IO.File.Exists(candidate))
                    {
                        foreach (var line in System.IO.File.ReadAllLines(candidate))
                        {
                            var trimmed = line.Trim();
                            if (trimmed.StartsWith("#") || string.IsNullOrWhiteSpace(trimmed)) continue;
                            if (trimmed.StartsWith("DB_PASSWORD=", StringComparison.OrdinalIgnoreCase))
                            {
                                var val = trimmed.Substring("DB_PASSWORD=".Length).Trim().Trim('"').Trim('\'');
                                if (!string.IsNullOrWhiteSpace(val))
                                {
                                    password = val;
                                    break;
                                }
                            }
                        }
                        if (!string.IsNullOrWhiteSpace(password)) break;
                    }
                }
                if (!string.IsNullOrWhiteSpace(password)) break;
                searchDir = searchDir.Parent;
            }
        }
        password ??= "";

        var host = Environment.GetEnvironmentVariable("DB_HOST") 
                   ?? configuration["DB_HOST"];
        var port = Environment.GetEnvironmentVariable("DB_PORT") 
                   ?? configuration["DB_PORT"];
        var db = Environment.GetEnvironmentVariable("DB_NAME") 
                 ?? configuration["DB_NAME"];
        var user = Environment.GetEnvironmentVariable("DB_USER") 
                   ?? configuration["DB_USER"];

        var resolved = rawConnStr.Replace("${DB_PASSWORD}", password);

        if (!string.IsNullOrWhiteSpace(host))
        {
            resolved = Regex.Replace(resolved, @"Host=[^;]+", $"Host={host}", RegexOptions.IgnoreCase);
        }
        if (!string.IsNullOrWhiteSpace(port))
        {
            resolved = Regex.Replace(resolved, @"Port=[^;]+", $"Port={port}", RegexOptions.IgnoreCase);
        }
        if (!string.IsNullOrWhiteSpace(db))
        {
            resolved = Regex.Replace(resolved, @"Database=[^;]+", $"Database={db}", RegexOptions.IgnoreCase);
        }
        if (!string.IsNullOrWhiteSpace(user))
        {
            resolved = Regex.Replace(resolved, @"Username=[^;]+", $"Username={user}", RegexOptions.IgnoreCase);
        }

        var isTestContext = Environment.GetEnvironmentVariable("TEST_RUN") == "true"
            || AppDomain.CurrentDomain.GetAssemblies().Any(a => a.FullName != null && (a.FullName.StartsWith("FactoryMms.Tests") || a.FullName.StartsWith("xunit")));

        if (isTestContext)
        {
            var match = Regex.Match(resolved, @"Database=([^;]+)", RegexOptions.IgnoreCase);
            if (match.Success && match.Groups[1].Value.Trim().Equals("FactoryManagementSystem", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "SAFETY GUARD: Connection string points to production database 'FactoryManagementSystem' during a test run! " +
                    "Tests must run against 'FactoryManagementSystem_Test'. Resolved: " + resolved);
            }
        }

        return resolved;
    }
}
