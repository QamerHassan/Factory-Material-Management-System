using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FactoryMms.Infrastructure.Services;

/// <summary>
/// Central workflow service for material requests.
/// ALL status transitions go through TransitionAsync() which enforces the state machine,
/// writes a request_status_history row and an audit_log row in the same transaction.
/// </summary>
public class RequestWorkflowService : IRequestWorkflowService
{
    private readonly AppDbContext _db;
    private readonly IAuditLogService _audit;
    private readonly IBatchReservationService _reservationService;
    private readonly ILogger<RequestWorkflowService> _logger;

    // ── State machine: allowed from → to transitions ──────────────────────────
    private static readonly Dictionary<string, HashSet<string>> AllowedTransitions = new()
    {
        [RequestStatus.Draft]            = new() { RequestStatus.Submitted, RequestStatus.Cancelled },
        [RequestStatus.Submitted]        = new() { RequestStatus.PendingCheck },
        [RequestStatus.PendingCheck]     = new() { RequestStatus.Checked, RequestStatus.RejectedCheck, RequestStatus.Cancelled },
        [RequestStatus.RejectedCheck]    = new() { RequestStatus.Cancelled, RequestStatus.Draft },
        [RequestStatus.Checked]          = new() { RequestStatus.PendingApproval, RequestStatus.Cancelled },
        [RequestStatus.PendingApproval]  = new() { RequestStatus.Approved, RequestStatus.RejectedApproval, RequestStatus.Cancelled },
        [RequestStatus.RejectedApproval] = new() { RequestStatus.Cancelled, RequestStatus.Draft },
        [RequestStatus.Approved]         = new() { RequestStatus.ReadyForGate },
        [RequestStatus.ReadyForGate]     = new() { RequestStatus.Completed, RequestStatus.PendingApproval, RequestStatus.Expired, RequestStatus.Cancelled },
        [RequestStatus.Completed]        = new HashSet<string>(),
        [RequestStatus.Cancelled]        = new HashSet<string>(),
        [RequestStatus.Expired]          = new HashSet<string>(),
    };

    public RequestWorkflowService(
        AppDbContext db,
        IAuditLogService audit,
        IBatchReservationService reservationService,
        ILogger<RequestWorkflowService> logger)
    {
        _db = db;
        _audit = audit;
        _reservationService = reservationService;
        _logger = logger;
    }

    // ── Public API ─────────────────────────────────────────────────────────────

    public async Task<MaterialRequestDto> CreateDraftAsync(Guid userId, CreateRequestDto dto)
    {
        // Validate type
        if (dto.RequestType != RequestType.In && dto.RequestType != RequestType.Out)
            throw new ArgumentException("Request type must be 'IN' or 'OUT'.");

        // Generate request number atomically
        var seqName = dto.RequestType == RequestType.In ? "REQ-IN" : "REQ-OUT";
        var requestNo = await GenerateRequestNumberAsync(seqName, dto.RequestType);

        // Validate items (if any provided at draft stage)
        if (dto.Items.Count > 50)
            throw new ArgumentException("A request cannot have more than 50 items.");

        await ValidateItemsAsync(dto.Items, checkStock: false);
        CheckDuplicateMaterials(dto.Items);

        var request = new MaterialRequest
        {
            Id = Guid.NewGuid(),
            RequestNo = requestNo,
            RequestType = dto.RequestType,
            RequestedBy = userId,
            SupplierId = dto.SupplierId,
            Destination = dto.Destination,
            VehicleId = dto.VehicleId,
            DriverId = dto.DriverId,
            Reason = dto.Reason,
            Status = RequestStatus.Draft,
            RequestedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            RowVersion = 0
        };

        foreach (var item in dto.Items)
        {
            request.RequestItems.Add(new RequestItem
            {
                Id = Guid.NewGuid(),
                MaterialId = item.MaterialId,
                RequestedQuantity = item.RequestedQuantity,
                Remarks = item.Remarks,
                CreatedAt = DateTime.UtcNow
            });
        }

        _db.MaterialRequests.Add(request);

        // Initial status history row
        _db.RequestStatusHistories.Add(new RequestStatusHistory
        {
            Id = Guid.NewGuid(),
            RequestId = request.Id,
            FromStatus = null,
            ToStatus = RequestStatus.Draft,
            ChangedBy = userId,
            Comment = "Draft created",
            ChangedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        await _audit.LogAsync("CREATE", "MaterialRequest", request.Id,
            null, new { request.RequestNo, request.RequestType, request.Status }, userId);

        _logger.LogInformation("Draft created: {RequestNo} by user {UserId}", requestNo, userId);
        return await GetByIdInternalAsync(request.Id);
    }

    public async Task<MaterialRequestDto> UpdateDraftAsync(Guid userId, Guid requestId, UpdateRequestDto dto)
    {
        var request = await LoadRequestAsync(requestId);

        // Only owner can edit; only DRAFT allowed (throw KeyNotFoundException to avoid leaking existence via 403)
        if (request.RequestedBy != userId)
            throw new KeyNotFoundException("Request not found.");
        if (request.Status != RequestStatus.Draft)
            throw new InvalidOperationException($"INVALID_TRANSITION: Cannot edit a request in status '{request.Status}'. Only DRAFT requests can be edited.");

        if (dto.Items.Count > 50)
            throw new ArgumentException("A request cannot have more than 50 items.");

        await ValidateItemsAsync(dto.Items, checkStock: false);
        CheckDuplicateMaterials(dto.Items);

        // Remove old items and replace
        var oldItems = await _db.RequestItems.Where(i => i.RequestId == requestId).ToListAsync();
        _db.RequestItems.RemoveRange(oldItems);

        request.SupplierId = dto.SupplierId;
        request.Destination = dto.Destination;
        request.VehicleId = dto.VehicleId;
        request.DriverId = dto.DriverId;
        request.Reason = dto.Reason;
        request.UpdatedAt = DateTime.UtcNow;

        foreach (var item in dto.Items)
        {
            _db.RequestItems.Add(new RequestItem
            {
                Id = Guid.NewGuid(),
                RequestId = requestId,
                MaterialId = item.MaterialId,
                RequestedQuantity = item.RequestedQuantity,
                Remarks = item.Remarks,
                CreatedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        return await GetByIdInternalAsync(requestId);
    }

    public async Task<MaterialRequestDto> SubmitAsync(Guid userId, Guid requestId)
    {
        var request = await LoadRequestAsync(requestId, includeItems: true);

        if (request.RequestedBy != userId)
            throw new KeyNotFoundException("Request not found.");
        if (request.Status != RequestStatus.Draft)
            throw new InvalidOperationException($"INVALID_TRANSITION: Cannot submit a request in status '{request.Status}'. Already submitted.");

        // Load items with materials
        var items = await _db.RequestItems
            .Include(i => i.Material)
            .Where(i => i.RequestId == requestId)
            .ToListAsync();

        if (!items.Any())
            throw new ArgumentException("At least one item is required to submit a request.");

        // Validate header completeness
        if (request.RequestType == RequestType.In && request.SupplierId == null)
            throw new ArgumentException("Supplier is required for IN requests.");
        if (request.RequestType == RequestType.Out && string.IsNullOrWhiteSpace(request.Destination))
            throw new ArgumentException("Destination is required for OUT requests.");
        if (request.VehicleId == null)
            throw new ArgumentException("Vehicle is required to submit a request.");
        if (request.DriverId == null)
            throw new ArgumentException("Driver is required to submit a request.");
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new ArgumentException("Reason is required to submit a request.");

        // Validate referenced entities are active
        await ValidateActiveReferencesAsync(request);

        // Validate items are active
        foreach (var item in items)
        {
            if (!item.Material.IsActive)
                throw new ArgumentException($"Material '{item.Material.Name}' is inactive and cannot be included in a request.");
        }

        // Single transaction: DRAFT→SUBMITTED→PENDING_CHECK + QR row + notifications
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var now = DateTime.UtcNow;
            request.SubmittedAt = now;
            request.UpdatedAt = now;

            // Transition 1: DRAFT → SUBMITTED
            await TransitionInternalAsync(request, RequestStatus.Submitted, userId, "Submitted by requester");

            // Transition 2: SUBMITTED → PENDING_CHECK (automatic)
            await TransitionInternalAsync(request, RequestStatus.PendingCheck, null, "Auto-moved to pending check");

            // QR code row
            _db.QrCodes.Add(new QrCode
            {
                Id = Guid.NewGuid(),
                RequestId = requestId,
                QrValue = request.RequestNo,
                IsActive = true,
                CreatedAt = now
            });

            // Notify all active CHECKERs
            var checkers = await _db.Users
                .Include(u => u.Roles)
                .Where(u => u.IsActive && u.Roles.Any(r => r.Name == "CHECKER"))
                .ToListAsync();

            foreach (var checker in checkers)
            {
                _db.Notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = checker.Id,
                    Title = $"New {request.RequestType} Request Awaiting Check",
                    Message = $"Request {request.RequestNo} has been submitted and is awaiting physical inspection.",
                    NotificationType = "REQUEST_CHECK",
                    IsRead = false,
                    CreatedAt = now
                });
            }

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            await _audit.LogAsync("SUBMIT", "MaterialRequest", requestId,
                null, new { request.RequestNo, Status = RequestStatus.PendingCheck }, userId);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }

        return await GetByIdInternalAsync(requestId);
    }

    public async Task<MaterialRequestDto> CancelAsync(Guid userId, Guid requestId, CancelRequestDto dto)
    {
        var request = await LoadRequestAsync(requestId);

        // Look up the caller's role
        var callerUser = await _db.Users.Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new KeyNotFoundException("User not found.");
        var isAdmin = callerUser.Roles.Any(r => r.Name == "ADMIN");
        var isManager = callerUser.Roles.Any(r => r.Name == "MANAGER");
        var isRequester = request.RequestedBy == userId;

        // Permission check (throw 404 on unauthorized caller to prevent leaking existence)
        if (!isAdmin && !isRequester && !(isManager && request.Status == RequestStatus.ReadyForGate))
            throw new KeyNotFoundException("Request not found.");

        if (isRequester && !isAdmin)
        {
            var requesterCancellable = new[] { RequestStatus.Draft, RequestStatus.Submitted, RequestStatus.PendingCheck, RequestStatus.Checked, RequestStatus.RejectedCheck, RequestStatus.RejectedApproval };
            if (!requesterCancellable.Contains(request.Status))
                throw new InvalidOperationException($"INVALID_TRANSITION: Requester cannot cancel a request in status '{request.Status}'.");
        }
        else if (isManager && !isAdmin && request.Status == RequestStatus.ReadyForGate)
        {
            // Allowed for manager
        }
        else if (isAdmin)
        {
            var adminCancellable = new[] { RequestStatus.Draft, RequestStatus.Submitted, RequestStatus.PendingCheck, RequestStatus.RejectedCheck, RequestStatus.Checked, RequestStatus.PendingApproval, RequestStatus.RejectedApproval, RequestStatus.Approved, RequestStatus.ReadyForGate };
            if (!adminCancellable.Contains(request.Status))
                throw new InvalidOperationException($"INVALID_TRANSITION: Cannot cancel a request in status '{request.Status}'.");
        }
        else
        {
            throw new InvalidOperationException($"INVALID_TRANSITION: Cannot cancel a request in status '{request.Status}'.");
        }

        // Release any active batch reservations on cancel
        await _reservationService.ReleaseAllocationsForRequestAsync(requestId, "CANCELLED");

        await TransitionInternalAsync(request, RequestStatus.Cancelled, userId, dto.Reason);

        var qrCode = await _db.QrCodes.FirstOrDefaultAsync(q => q.RequestId == requestId);
        if (qrCode != null)
        {
            qrCode.IsActive = false;
        }

        await _db.SaveChangesAsync();

        await _audit.LogAsync("CANCEL", "MaterialRequest", requestId,
            null, new { request.RequestNo, dto.Reason }, userId);

        return await GetByIdInternalAsync(requestId);
    }

    public async Task<MaterialRequestDto> ResubmitAsync(Guid userId, Guid requestId, ResubmitRequestDto dto)
    {
        var request = await _db.MaterialRequests
            .Include(r => r.RequestItems)
            .FirstOrDefaultAsync(r => r.Id == requestId)
            ?? throw new KeyNotFoundException("Request not found.");

        var callerUser = await _db.Users.Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new KeyNotFoundException("User not found.");
        var isAdmin = callerUser.Roles.Any(r => r.Name == "ADMIN");

        if (!isAdmin && request.RequestedBy != userId)
            throw new KeyNotFoundException("Request not found.");

        if (request.Status != RequestStatus.RejectedCheck && request.Status != RequestStatus.RejectedApproval)
        {
            throw new InvalidOperationException($"INVALID_TRANSITION: Only rejected requests can be resubmitted. Current status: '{request.Status}'.");
        }

        // Release any active batch reservations on resubmit (if still present)
        await _reservationService.ReleaseAllocationsForRequestAsync(requestId, "RESUBMIT");

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var previousStatus = request.Status;

            // Update items if provided
            if (dto.Items != null && dto.Items.Count > 0)
            {
                if (dto.Items.Count > 50)
                    throw new ArgumentException("A request cannot have more than 50 items.");

                await ValidateItemsAsync(dto.Items, checkStock: false);
                CheckDuplicateMaterials(dto.Items);

                _db.RequestItems.RemoveRange(request.RequestItems);
                request.RequestItems.Clear();

                foreach (var item in dto.Items)
                {
                    request.RequestItems.Add(new RequestItem
                    {
                        Id = Guid.NewGuid(),
                        RequestId = requestId,
                        MaterialId = item.MaterialId,
                        RequestedQuantity = item.RequestedQuantity,
                        Remarks = item.Remarks,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            if (!string.IsNullOrWhiteSpace(dto.Reason))
            {
                request.Reason = dto.Reason.Trim();
            }

            request.UpdatedAt = DateTime.UtcNow;

            await TransitionInternalAsync(request, RequestStatus.Draft, userId, $"Resubmitted after {previousStatus}: {dto.Reason}");

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            await _audit.LogAsync("RESUBMIT", "MaterialRequest", requestId,
                new { PreviousStatus = previousStatus },
                new { request.RequestNo, Status = RequestStatus.Draft, dto.Reason }, userId);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }

        return await GetByIdInternalAsync(requestId);
    }

    public async Task<MaterialRequestDto> GetByIdAsync(Guid userId, string userRole, Guid requestId)
    {
        var request = await LoadRequestAsync(requestId);

        // Access control: EMPLOYEE sees only own; others see all
        var role = userRole.ToUpper();
        if (role == "EMPLOYEE" && request.RequestedBy != userId)
            throw new KeyNotFoundException("Request not found."); // 404 — do not leak existence

        return await GetByIdInternalAsync(requestId);
    }

    public async Task<PagedResult<MaterialRequestDto>> GetListAsync(Guid userId, string userRole, RequestFilterParams filters)
    {
        var role = userRole.ToUpper();
        var query = _db.MaterialRequests.AsNoTracking().AsQueryable();

        // Scope by role
        if (role == "EMPLOYEE")
            query = query.Where(r => r.RequestedBy == userId);
        else if (filters.Mine)
            query = query.Where(r => r.RequestedBy == userId);

        // Filters
        if (!string.IsNullOrWhiteSpace(filters.Type))
            query = query.Where(r => r.RequestType == filters.Type.ToUpper());

        if (!string.IsNullOrWhiteSpace(filters.Status))
            query = query.Where(r => r.Status == filters.Status.ToUpper());

        if (filters.From.HasValue)
            query = query.Where(r => r.RequestedAt >= filters.From.Value);

        if (filters.To.HasValue)
            query = query.Where(r => r.RequestedAt <= filters.To.Value);

        if (filters.MaterialId.HasValue)
            query = query.Where(r => r.RequestItems.Any(i => i.MaterialId == filters.MaterialId.Value));

        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var searchLower = filters.Search.ToLower();
            query = query.Where(r => r.RequestNo.ToLower().Contains(searchLower));
        }

        var total = await query.CountAsync();

        // Sort
        query = filters.SortBy.ToLower() switch
        {
            "requestno" => filters.SortDescending ? query.OrderByDescending(r => r.RequestNo) : query.OrderBy(r => r.RequestNo),
            "status"    => filters.SortDescending ? query.OrderByDescending(r => r.Status)    : query.OrderBy(r => r.Status),
            _           => filters.SortDescending ? query.OrderByDescending(r => r.RequestedAt) : query.OrderBy(r => r.RequestedAt)
        };

        var skip = (filters.Page - 1) * filters.PageSize;
        var pageRequests = await query
            .AsSplitQuery()
            .Skip(skip)
            .Take(filters.PageSize)
            .Include(r => r.RequestedByNavigation)
            .Include(r => r.Supplier)
            .Include(r => r.Vehicle)
            .Include(r => r.Driver)
            .Include(r => r.QrCode)
            .Include(r => r.Inspection)
                .ThenInclude(i => i!.CheckedByNavigation)
            .Include(r => r.ApprovalHistories)
                .ThenInclude(a => a.ApprovedByNavigation)
            .Include(r => r.GateTransaction)
                .ThenInclude(g => g!.GateOperator)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
                    .ThenInclude(m => m.Unit)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
                    .ThenInclude(m => m.StockRows)
            .Include(r => r.StatusHistories)
                .ThenInclude(h => h.ChangedByNavigation)
            .ToListAsync();

        var items = pageRequests.Select(MapToDto).ToList();

        return new PagedResult<MaterialRequestDto>
        {
            Items = items,
            TotalCount = total,
            Page = filters.Page,
            PageSize = filters.PageSize
        };
    }

    public async Task<RequestSummaryDto> GetSummaryAsync(Guid userId, string userRole)
    {
        var role = userRole.ToUpper();
        var query = _db.MaterialRequests.AsNoTracking();
        if (role == "EMPLOYEE")
            query = query.Where(r => r.RequestedBy == userId);

        var groups = await query
            .GroupBy(r => new { r.Status, r.RequestType })
            .Select(g => new { g.Key.Status, g.Key.RequestType, Count = g.Count() })
            .ToListAsync();

        int Count(string status) => groups.Where(g => g.Status == status).Sum(g => g.Count);

        return new RequestSummaryDto
        {
            Draft            = Count(RequestStatus.Draft),
            Submitted        = Count(RequestStatus.Submitted),
            PendingCheck     = Count(RequestStatus.PendingCheck),
            Checked          = Count(RequestStatus.Checked),
            PendingApproval  = Count(RequestStatus.PendingApproval),
            Approved         = Count(RequestStatus.Approved),
            ReadyForGate     = Count(RequestStatus.ReadyForGate),
            Completed        = Count(RequestStatus.Completed),
            Cancelled        = Count(RequestStatus.Cancelled),
            Expired          = Count(RequestStatus.Expired),
            RejectedCheck    = Count(RequestStatus.RejectedCheck),
            RejectedApproval = Count(RequestStatus.RejectedApproval),
            TotalIn  = groups.Where(g => g.RequestType == "IN").Sum(g => g.Count),
            TotalOut = groups.Where(g => g.RequestType == "OUT").Sum(g => g.Count)
        };
    }

    // ── Internal helpers ──────────────────────────────────────────────────────

    /// <summary>
    /// Core state machine transition. Validates the transition, updates status,
    /// increments RowVersion, appends a status history row.
    /// Caller is responsible for calling SaveChangesAsync().
    /// </summary>
    private async Task TransitionInternalAsync(
        MaterialRequest request,
        string toStatus,
        Guid? changedBy,
        string? comment = null)
    {
        if (!AllowedTransitions.TryGetValue(request.Status, out var allowed) || !allowed.Contains(toStatus))
            throw new InvalidOperationException(
                $"INVALID_TRANSITION: Transition from '{request.Status}' to '{toStatus}' is not allowed.");

        var fromStatus = request.Status;
        request.Status = toStatus;
        request.UpdatedAt = DateTime.UtcNow;
        request.RowVersion++;

        _db.RequestStatusHistories.Add(new RequestStatusHistory
        {
            Id = Guid.NewGuid(),
            RequestId = request.Id,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ChangedBy = changedBy,
            Comment = comment,
            ChangedAt = DateTime.UtcNow
        });

        await Task.CompletedTask; // async-ready for future async validation
    }

    private async Task<string> GenerateRequestNumberAsync(string seqName, string type)
    {
        // Atomic increment using raw SQL to avoid race conditions
        var sql = """
            UPDATE number_sequences
            SET    last_value = last_value + 1,
                   updated_at = now()
            WHERE  name = @name
            RETURNING last_value;
            """;

        var conn = _db.Database.GetDbConnection() as NpgsqlConnection
            ?? throw new InvalidOperationException("Expected NpgsqlConnection.");

        if (conn.State != System.Data.ConnectionState.Open)
            await conn.OpenAsync();

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("name", seqName);

        var scalar = await cmd.ExecuteScalarAsync();
        if (scalar == null)
            throw new InvalidOperationException($"Sequence '{seqName}' not found in number_sequences table.");

        var nextVal = (long)scalar;
        return $"REQ-{type}-{nextVal:D6}";
    }

    private async Task<MaterialRequest> LoadRequestAsync(Guid requestId, bool includeItems = false)
    {
        var query = _db.MaterialRequests.AsQueryable();
        if (includeItems)
            query = query.Include(r => r.RequestItems);

        var request = await query.FirstOrDefaultAsync(r => r.Id == requestId);
        if (request == null)
            throw new KeyNotFoundException($"Request {requestId} not found.");
        return request;
    }

    private async Task ValidateItemsAsync(IList<RequestItemInputDto> items, bool checkStock)
    {
        var materialIds = items.Select(i => i.MaterialId).Distinct().ToList();
        var materials = await _db.Materials
            .Include(m => m.StockRows)
            .Where(m => materialIds.Contains(m.Id))
            .ToListAsync();

        var materialMap = materials.ToDictionary(m => m.Id);

        foreach (var item in items)
        {
            if (!materialMap.TryGetValue(item.MaterialId, out var mat))
                throw new ArgumentException($"Material {item.MaterialId} not found.");
            if (!mat.IsActive)
                throw new ArgumentException($"Material '{mat.Name}' is inactive.");
        }
    }

    private static void CheckDuplicateMaterials(IList<RequestItemInputDto> items)
    {
        var seen = new HashSet<Guid>();
        foreach (var item in items)
        {
            if (!seen.Add(item.MaterialId))
                throw new ArgumentException($"Duplicate material {item.MaterialId} in request items. Each material may appear only once per request.");
        }
    }

    private async Task ValidateActiveReferencesAsync(MaterialRequest request)
    {
        if (request.SupplierId.HasValue)
        {
            var supplier = await _db.Suppliers.FindAsync(request.SupplierId.Value);
            if (supplier == null || !supplier.IsActive)
                throw new ArgumentException("The referenced supplier is inactive or not found.");
        }
        if (request.VehicleId.HasValue)
        {
            var vehicle = await _db.Vehicles.FindAsync(request.VehicleId.Value);
            if (vehicle == null || !vehicle.IsActive)
                throw new ArgumentException("The referenced vehicle is inactive or not found.");
        }
        if (request.DriverId.HasValue)
        {
            var driver = await _db.Drivers.FindAsync(request.DriverId.Value);
            if (driver == null || !driver.IsActive)
                throw new ArgumentException("The referenced driver is inactive or not found.");
        }
    }

    private async Task<MaterialRequestDto> GetByIdInternalAsync(Guid requestId)
    {
        var request = await _db.MaterialRequests
            .AsNoTracking()
            .Include(r => r.RequestedByNavigation)
            .Include(r => r.Supplier)
            .Include(r => r.Vehicle)
            .Include(r => r.Driver)
            .Include(r => r.QrCode)
            .Include(r => r.Inspection)
                .ThenInclude(i => i!.CheckedByNavigation)
            .Include(r => r.ApprovalHistories)
                .ThenInclude(a => a.ApprovedByNavigation)
            .Include(r => r.GateTransaction)
                .ThenInclude(g => g!.GateOperator)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
                    .ThenInclude(m => m.Unit)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
                    .ThenInclude(m => m.StockRows)
            .Include(r => r.StatusHistories)
                .ThenInclude(h => h.ChangedByNavigation)
            .FirstOrDefaultAsync(r => r.Id == requestId)
            ?? throw new KeyNotFoundException("Request not found.");

        return MapToDto(request);
    }

    private static MaterialRequestDto MapToDto(MaterialRequest r)
    {
        var items = r.RequestItems.OrderBy(i => i.CreatedAt).Select(i =>
        {
            var currentStock = i.Material?.StockRows.Sum(s => s.Quantity) ?? 0m;
            return new RequestItemDto
            {
                Id = i.Id,
                MaterialId = i.MaterialId,
                MaterialCode = i.Material?.MaterialCode ?? "",
                MaterialName = i.Material?.Name ?? "",
                UnitAbbreviation = i.Material?.Unit?.Abbreviation ?? "",
                RequestedQuantity = i.RequestedQuantity,
                ActualQuantity = i.ActualQuantity,
                ConfirmedQuantity = i.ConfirmedQuantity,
                Remarks = i.Remarks,
                AvailableStock = r.RequestType == RequestType.Out ? currentStock : null,
                StockWarning = r.RequestType == RequestType.Out
                    && i.RequestedQuantity > currentStock
            };
        }).ToList();

        var history = r.StatusHistories
            .OrderBy(h => h.ChangedAt)
            .Select(h => new StatusHistoryDto
            {
                Id = h.Id,
                FromStatus = h.FromStatus,
                ToStatus = h.ToStatus,
                ChangedBy = h.ChangedBy,
                ChangedByName = h.ChangedByNavigation != null
                    ? $"{h.ChangedByNavigation.FullName}" : null,
                Comment = h.Comment,
                ChangedAt = h.ChangedAt
            }).ToList();

        InspectionDto? inspection = null;
        if (r.Inspection != null)
        {
            inspection = new InspectionDto
            {
                Id = r.Inspection.Id,
                RequestId = r.Inspection.RequestId,
                CheckedBy = r.Inspection.CheckedBy,
                CheckedByName = r.Inspection.CheckedByNavigation?.FullName ?? "",
                Result = r.Inspection.Result,
                Remarks = r.Inspection.Remarks,
                CheckedAt = r.Inspection.CheckedAt
            };
        }

        ApprovalDto? approval = null;
        var latestApproval = r.ApprovalHistories?.OrderByDescending(a => a.CreatedAt).FirstOrDefault();
        if (latestApproval != null)
        {
            approval = new ApprovalDto
            {
                Id = latestApproval.Id,
                RequestId = latestApproval.RequestId,
                ApprovedBy = latestApproval.ApprovedBy,
                ApprovedByName = latestApproval.ApprovedByNavigation?.FullName ?? "",
                Action = latestApproval.Action,
                Remarks = latestApproval.Remarks,
                CreatedAt = latestApproval.CreatedAt
            };
        }

        GateDto? gate = null;
        if (r.GateTransaction != null)
        {
            gate = new GateDto
            {
                Id = r.GateTransaction.Id,
                RequestId = r.GateTransaction.RequestId,
                GateOperatorId = r.GateTransaction.GateOperatorId,
                GateOperatorName = r.GateTransaction.GateOperator?.FullName ?? "",
                GateAction = r.GateTransaction.GateAction,
                ScanMethod = r.GateTransaction.ScanMethod,
                VehicleNumber = r.GateTransaction.VehicleNumber,
                DriverName = r.GateTransaction.DriverName,
                ConfirmedAt = r.GateTransaction.ConfirmedAt,
                Remarks = r.GateTransaction.Remarks
            };
        }

        return new MaterialRequestDto
        {
            Id = r.Id,
            RequestNo = r.RequestNo,
            RequestType = r.RequestType,
            Status = r.Status,
            RequestedBy = r.RequestedBy,
            RequestedByName = r.RequestedByNavigation?.FullName ?? "",
            SupplierId = r.SupplierId,
            SupplierName = r.Supplier?.Name,
            VehicleId = r.VehicleId,
            VehicleNumber = r.Vehicle?.VehicleNumber,
            DriverId = r.DriverId,
            DriverName = r.Driver?.Name,
            Destination = r.Destination,
            Reason = r.Reason,
            RequestedAt = r.RequestedAt,
            SubmittedAt = r.SubmittedAt,
            CompletedAt = r.CompletedAt,
            ExpiresAt = r.ExpiresAt,
            GateVarianceRemarks = r.GateVarianceRemarks,
            CreatedAt = r.CreatedAt,
            UpdatedAt = r.UpdatedAt,
            RowVersion = r.RowVersion,
            QrValue = r.QrCode?.QrValue,
            Items = items,
            StatusHistory = history,
            Inspection = inspection,
            Approval = approval,
            Gate = gate
        };
    }
}
