using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class AuditLogService : IAuditLogService
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<AuditLogService> _logger;

    public AuditLogService(
        AppDbContext dbContext,
        ILogger<AuditLogService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task LogAsync(
        string action,
        string entityName,
        Guid? entityId,
        object? oldValues,
        object? newValues,
        Guid? userId = null,
        string? ipAddress = null)
    {
        try
        {
            var jsonOptions = new JsonSerializerOptions
            {
                WriteIndented = false,
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            };

            var auditLog = new AuditLog
            {
                Id = Guid.NewGuid(),
                Action = action,
                EntityName = entityName,
                EntityId = entityId,
                OldValues = SerializeAndMask(oldValues, jsonOptions),
                NewValues = SerializeAndMask(newValues, jsonOptions),
                UserId = userId,
                IpAddress = ipAddress,
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.AuditLogs.Add(auditLog);
            await _dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record audit log for action {Action} on {EntityName} ({EntityId})", action, entityName, entityId);
        }
    }

    /// <summary>
    /// Serializes an object to JSON and recursively masks sensitive fields:
    /// password, hash, token, refresh_token, secret, jwt.
    /// </summary>
    public static string? SerializeAndMask(object? value, JsonSerializerOptions? options = null)
    {
        if (value == null) return null;

        var opt = options ?? new JsonSerializerOptions
        {
            WriteIndented = false,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        var node = JsonSerializer.SerializeToNode(value, opt);
        if (node == null) return null;

        MaskNode(node);
        return node.ToJsonString();
    }

    private static void MaskNode(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            var keysToMask = new List<string>();
            foreach (var kvp in obj)
            {
                var keyLower = kvp.Key.ToLowerInvariant();
                if (keyLower.Contains("password") ||
                    keyLower.Contains("hash") ||
                    keyLower.Contains("token") ||
                    keyLower.Contains("secret") ||
                    keyLower.Contains("jwt") ||
                    (keyLower.Contains("key") && !keyLower.Contains("foreignkey")))
                {
                    keysToMask.Add(kvp.Key);
                }
                else if (kvp.Value != null)
                {
                    MaskNode(kvp.Value);
                }
            }

            foreach (var k in keysToMask)
            {
                obj[k] = "***MASKED***";
            }
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
            {
                if (item != null)
                {
                    MaskNode(item);
                }
            }
        }
    }
}
