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

        var password = Environment.GetEnvironmentVariable("DB_PASSWORD") 
                       ?? configuration["DB_PASSWORD"] 
                       ?? "";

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

        return resolved;
    }
}
