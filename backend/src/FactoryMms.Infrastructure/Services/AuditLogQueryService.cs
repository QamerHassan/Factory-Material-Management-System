using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Reports;
using FactoryMms.Application.Interfaces;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FactoryMms.Infrastructure.Services;

/// <summary>
/// Read-only audit log query service. Returns paged audit_logs joined with users.
/// </summary>
public class AuditLogQueryService : IAuditLogQueryService
{
    private readonly AppDbContext _db;

    public AuditLogQueryService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(AuditLogFilterParams filter)
    {
        var query = _db.AuditLogs
            .AsNoTracking()
            .Include(a => a.User)
            .AsQueryable();

        // Filters
        if (!string.IsNullOrWhiteSpace(filter.Action))
            query = query.Where(a => a.Action.Contains(filter.Action));

        if (!string.IsNullOrWhiteSpace(filter.EntityName))
            query = query.Where(a => a.EntityName == filter.EntityName);

        if (!string.IsNullOrWhiteSpace(filter.UserId) && Guid.TryParse(filter.UserId, out var userGuid))
            query = query.Where(a => a.UserId == userGuid);

        if (filter.From.HasValue)
            query = query.Where(a => a.CreatedAt >= filter.From.Value);

        if (filter.To.HasValue)
            query = query.Where(a => a.CreatedAt <= filter.To.Value.AddDays(1).AddSeconds(-1));

        var total = await query.CountAsync();
        var page = filter.Page < 1 ? 1 : filter.Page;
        var pageSize = filter.PageSize < 1 ? 25 : filter.PageSize > 100 ? 100 : filter.PageSize;
        var skip = (page - 1) * pageSize;

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip(skip)
            .Take(pageSize)
            .Select(a => new AuditLogDto
            {
                Id = a.Id,
                Action = a.Action,
                EntityName = a.EntityName,
                EntityId = a.EntityId,
                OldValues = a.OldValues,
                NewValues = a.NewValues,
                IpAddress = a.IpAddress,
                UserId = a.UserId,
                UserName = a.User != null ? a.User.FullName : null,
                CreatedAt = a.CreatedAt,
            })
            .ToListAsync();

        return new PagedResult<AuditLogDto>(items, total, page, pageSize);
    }

    public async Task<List<string>> GetDistinctActionsAsync()
    {
        return await _db.AuditLogs
            .AsNoTracking()
            .Select(a => a.Action)
            .Distinct()
            .OrderBy(a => a)
            .ToListAsync();
    }

    public async Task<List<string>> GetDistinctEntityNamesAsync()
    {
        return await _db.AuditLogs
            .AsNoTracking()
            .Select(a => a.EntityName)
            .Distinct()
            .OrderBy(a => a)
            .ToListAsync();
    }
}
