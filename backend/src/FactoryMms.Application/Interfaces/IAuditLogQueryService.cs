using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Reports;

namespace FactoryMms.Application.Interfaces;

/// <summary>
/// Read-only audit log query service (Phase 8).
/// </summary>
public interface IAuditLogQueryService
{
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogFilterParams filter);
    Task<List<string>> GetDistinctActionsAsync();
    Task<List<string>> GetDistinctEntityNamesAsync();
}
