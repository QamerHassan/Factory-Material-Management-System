using System;
using System.Threading.Tasks;

namespace FactoryMms.Application.Interfaces;

public interface IAuditLogService
{
    Task LogAsync(string action, string entityName, Guid? entityId, object? oldValues, object? newValues, Guid? userId = null, string? ipAddress = null);
}
