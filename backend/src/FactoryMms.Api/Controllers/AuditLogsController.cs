using System.Collections.Generic;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Reports;
using FactoryMms.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FactoryMms.Api.Controllers;

/// <summary>
/// Read-only audit log inspection endpoints. Restricted to Administrators.
/// </summary>
[ApiController]
[Route("api/v1/audit-logs")]
[Authorize(Roles = "ADMIN,Admin")]
public class AuditLogsController : ControllerBase
{
    private readonly IAuditLogQueryService _auditLogService;

    public AuditLogsController(IAuditLogQueryService auditLogService)
    {
        _auditLogService = auditLogService;
    }

    /// <summary>
    /// Paginated audit logs with optional filters (action, entityName, userId, date range).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AuditLogDto>>), 200)]
    public async Task<IActionResult> GetAuditLogs([FromQuery] AuditLogFilterParams filter)
    {
        var result = await _auditLogService.GetAuditLogsAsync(filter);
        return Ok(ApiResponse<PagedResult<AuditLogDto>>.Ok(result));
    }

    /// <summary>
    /// Distinct action names for dropdown filtering.
    /// </summary>
    [HttpGet("actions")]
    [ProducesResponseType(typeof(ApiResponse<List<string>>), 200)]
    public async Task<IActionResult> GetDistinctActions()
    {
        var result = await _auditLogService.GetDistinctActionsAsync();
        return Ok(ApiResponse<List<string>>.Ok(result));
    }

    /// <summary>
    /// Distinct entity names for dropdown filtering.
    /// </summary>
    [HttpGet("entity-names")]
    [ProducesResponseType(typeof(ApiResponse<List<string>>), 200)]
    public async Task<IActionResult> GetDistinctEntityNames()
    {
        var result = await _auditLogService.GetDistinctEntityNamesAsync();
        return Ok(ApiResponse<List<string>>.Ok(result));
    }
}
