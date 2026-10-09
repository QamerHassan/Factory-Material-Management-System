using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Approvals;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class ApprovalWorkflowService : IApprovalWorkflowService
{
    private readonly AppDbContext _db;
    private readonly IAuditLogService _audit;
    private readonly IConfiguration _configuration;
    private readonly IQrTokenService _qrTokenService;
    private readonly IBatchReservationService _reservationService;
    private readonly ILogger<ApprovalWorkflowService> _logger;

    private static readonly Dictionary<string, HashSet<string>> AllowedTransitions = new()
    {
        [RequestStatus.PendingApproval]  = new() { RequestStatus.Approved, RequestStatus.RejectedApproval, RequestStatus.Cancelled },
        [RequestStatus.Approved]         = new() { RequestStatus.ReadyForGate, RequestStatus.Cancelled },
    };

    public ApprovalWorkflowService(
        AppDbContext db,
        IAuditLogService audit,
        IConfiguration configuration,
        IQrTokenService qrTokenService,
        IBatchReservationService reservationService,
        ILogger<ApprovalWorkflowService> logger)
    {
        _db = db;
        _audit = audit;
        _configuration = configuration;
        _qrTokenService = qrTokenService;
        _reservationService = reservationService;
        _logger = logger;
    }

    public async Task<PagedResult<PendingApprovalDto>> GetPendingApprovalsAsync(PendingApprovalFilterParams filter)
    {
        var query = _db.MaterialRequests
            .AsNoTracking()
            .Include(r => r.RequestedByNavigation)
            .Include(r => r.Supplier)
            .Include(r => r.Vehicle)
            .Include(r => r.Driver)
            .Include(r => r.Inspection)
                .ThenInclude(i => i!.CheckedByNavigation)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
            .Where(r => r.Status == RequestStatus.PendingApproval);

        if (!string.IsNullOrWhiteSpace(filter.Type))
        {
            var typeUpper = filter.Type.Trim().ToUpperInvariant();
            query = query.Where(r => r.RequestType == typeUpper);
        }

        if (filter.HasVariance.HasValue)
        {
            if (filter.HasVariance.Value)
            {
                query = query.Where(r => r.RequestItems.Any(i => i.ActualQuantity.HasValue && i.ActualQuantity.Value != i.RequestedQuantity));
            }
            else
            {
                query = query.Where(r => r.RequestItems.All(i => !i.ActualQuantity.HasValue || i.ActualQuantity.Value == i.RequestedQuantity));
            }
        }

        if (filter.From.HasValue)
        {
            query = query.Where(r => r.RequestedAt >= filter.From.Value);
        }

        if (filter.To.HasValue)
        {
            query = query.Where(r => r.RequestedAt <= filter.To.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim().ToLower();
            query = query.Where(r =>
                r.RequestNo.ToLower().Contains(s) ||
                r.RequestedByNavigation.FullName.ToLower().Contains(s) ||
                (r.Supplier != null && r.Supplier.Name.ToLower().Contains(s)) ||
                (r.Destination != null && r.Destination.ToLower().Contains(s)) ||
                (r.Inspection != null && r.Inspection.CheckedByNavigation.FullName.ToLower().Contains(s)) ||
                r.RequestItems.Any(i => i.Material.Name.ToLower().Contains(s) || i.Material.MaterialCode.ToLower().Contains(s)));
        }

        // Sort default: oldest check completion first (FIFO)
        query = query.OrderBy(r => r.Inspection != null ? r.Inspection.CheckedAt : (r.SubmittedAt ?? r.CreatedAt))
                     .ThenBy(r => r.CreatedAt);

        var totalCount = await query.CountAsync();
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        var rawItems = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var now = DateTime.UtcNow;
        var items = rawItems.Select(r =>
        {
            var waitFrom = r.Inspection?.CheckedAt ?? r.SubmittedAt ?? r.CreatedAt;
            var diff = now - waitFrom;
            var totalMinutes = Math.Max(0, diff.TotalMinutes);
            string waitStr = totalMinutes >= 60
                ? $"{(int)(totalMinutes / 60)}h {(int)(totalMinutes % 60)}m"
                : $"{(int)totalMinutes}m";

            var hasVariance = r.RequestItems.Any(i => i.ActualQuantity.HasValue && i.ActualQuantity.Value != i.RequestedQuantity);
            var totalVariance = r.RequestItems.Sum(i => i.ActualQuantity.HasValue ? Math.Abs(i.ActualQuantity.Value - i.RequestedQuantity) : 0m);

            return new PendingApprovalDto
            {
                Id = r.Id,
                RequestNo = r.RequestNo,
                RequestType = r.RequestType,
                RequestedBy = r.RequestedBy,
                RequestedByName = r.RequestedByNavigation?.FullName ?? "",
                SubmittedAt = r.SubmittedAt,
                CheckedAt = r.Inspection?.CheckedAt,
                CheckedBy = r.Inspection?.CheckedBy,
                CheckedByName = r.Inspection?.CheckedByNavigation?.FullName,
                InspectionResult = r.Inspection?.Result,
                InspectionRemarks = r.Inspection?.Remarks,
                ItemCount = r.RequestItems.Count,
                HasVariance = hasVariance,
                TotalVarianceQty = totalVariance,
                WaitingDuration = waitStr,
                WaitingMinutes = Math.Round(totalMinutes, 1),
                SupplierName = r.Supplier?.Name,
                Destination = r.Destination,
                VehicleNumber = r.Vehicle?.VehicleNumber,
                DriverName = r.Driver?.Name,
                Reason = r.Reason,
                RowVersion = r.RowVersion
            };
        }).ToList();

        return new PagedResult<PendingApprovalDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<ApprovalDetailDto> GetApprovalDetailAsync(Guid requestId, Guid currentUserId, bool isAdmin)
    {
        var request = await _db.MaterialRequests
            .AsNoTracking()
            .Include(r => r.RequestedByNavigation)
            .Include(r => r.Supplier)
            .Include(r => r.Vehicle)
            .Include(r => r.Driver)
            .Include(r => r.Inspection)
                .ThenInclude(i => i!.CheckedByNavigation)
            .Include(r => r.ApprovalHistories)
                .ThenInclude(a => a.ApprovedByNavigation)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
                    .ThenInclude(m => m.Unit)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
                    .ThenInclude(m => m.StockRows)
            .Include(r => r.StatusHistories)
                .ThenInclude(h => h.ChangedByNavigation)
            .FirstOrDefaultAsync(r => r.Id == requestId)
            ?? throw new KeyNotFoundException($"Request {requestId} not found.");

        var items = request.RequestItems.OrderBy(i => i.CreatedAt).Select(i =>
        {
            var currentStock = i.Material?.StockRows.Sum(s => s.Quantity) ?? 0m;
            return new ApprovalItemDto
            {
                Id = i.Id,
                MaterialId = i.MaterialId,
                MaterialCode = i.Material?.MaterialCode ?? "",
                MaterialName = i.Material?.Name ?? "",
                UnitAbbreviation = i.Material?.Unit?.Abbreviation ?? "",
                RequestedQuantity = i.RequestedQuantity,
                ActualQuantity = i.ActualQuantity,
                Remarks = i.Remarks,
                AvailableStock = request.RequestType == RequestType.Out ? currentStock : null,
                StockWarning = request.RequestType == RequestType.Out
                    && i.RequestedQuantity > currentStock
            };
        }).ToList();

        var history = request.StatusHistories
            .OrderBy(h => h.ChangedAt)
            .Select(h => new StatusHistoryDto
            {
                Id = h.Id,
                FromStatus = h.FromStatus,
                ToStatus = h.ToStatus,
                ChangedBy = h.ChangedBy,
                ChangedByName = h.ChangedByNavigation != null ? h.ChangedByNavigation.FullName : null,
                Comment = h.Comment,
                ChangedAt = h.ChangedAt
            }).ToList();

        InspectionDto? inspectionDto = null;
        if (request.Inspection != null)
        {
            inspectionDto = new InspectionDto
            {
                Id = request.Inspection.Id,
                RequestId = request.Inspection.RequestId,
                CheckedBy = request.Inspection.CheckedBy,
                CheckedByName = request.Inspection.CheckedByNavigation?.FullName ?? "",
                Result = request.Inspection.Result,
                Remarks = request.Inspection.Remarks,
                CheckedAt = request.Inspection.CheckedAt
            };
        }

        ApprovalDto? approvalDto = null;
        var latestApproval = request.ApprovalHistories?.OrderByDescending(a => a.CreatedAt).FirstOrDefault();
        if (latestApproval != null)
        {
            approvalDto = new ApprovalDto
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

        var hasVariance = request.RequestItems.Any(i => i.ActualQuantity.HasValue && i.ActualQuantity.Value != i.RequestedQuantity);
        var totalVariance = request.RequestItems.Sum(i => i.ActualQuantity.HasValue ? Math.Abs(i.ActualQuantity.Value - i.RequestedQuantity) : 0m);

        return new ApprovalDetailDto
        {
            Id = request.Id,
            RequestNo = request.RequestNo,
            RequestType = request.RequestType,
            Status = request.Status,
            RequestedBy = request.RequestedBy,
            RequestedByName = request.RequestedByNavigation?.FullName ?? "",
            RequestedAt = request.RequestedAt,
            SubmittedAt = request.SubmittedAt,
            SupplierName = request.Supplier?.Name,
            Destination = request.Destination,
            VehicleNumber = request.Vehicle?.VehicleNumber,
            DriverName = request.Driver?.Name,
            Reason = request.Reason,
            GateVarianceRemarks = request.GateVarianceRemarks,
            ExpiresAt = request.ExpiresAt,
            RowVersion = request.RowVersion,
            HasVariance = hasVariance,
            TotalVarianceQty = totalVariance,
            Items = items,
            Inspection = inspectionDto,
            Approval = approvalDto,
            StatusHistory = history
        };
    }

    public async Task<MaterialRequestDto> SubmitApprovalAsync(
        Guid requestId,
        SubmitApprovalDto dto,
        Guid currentUserId,
        string? ipAddress)
    {
        var request = await _db.MaterialRequests
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
            .Include(r => r.Inspection)
            .Include(r => r.ApprovalHistories)
            .FirstOrDefaultAsync(r => r.Id == requestId)
            ?? throw new KeyNotFoundException($"Request {requestId} not found.");

        // Segregation of duties: approver cannot be the requester
        if (request.RequestedBy == currentUserId)
        {
            throw new InvalidOperationException("Segregation of duties: You cannot approve a request that you created.");
        }

        // Segregation of duties: approver cannot be the checker
        if (request.Inspection != null && request.Inspection.CheckedBy == currentUserId)
        {
            throw new InvalidOperationException("Segregation of duties: You cannot approve a request that you inspected.");
        }

        // Concurrency token check
        if (request.RowVersion != dto.RowVersion)
        {
            throw new DbUpdateConcurrencyException("The request was modified by another user. Please refresh and try again.");
        }

        // Status check
        if (request.Status != RequestStatus.PendingApproval)
        {
            throw new InvalidOperationException($"INVALID_TRANSITION: Request {request.RequestNo} is in status '{request.Status}', expected '{RequestStatus.PendingApproval}'.");
        }

        var actionUpper = dto.Action.Trim().ToUpperInvariant();
        if (actionUpper != "APPROVED" && actionUpper != "REJECTED")
        {
            throw new ArgumentException("Action must be either 'APPROVED' or 'REJECTED'.");
        }

        var hasVariance = request.RequestItems.Any(i => i.ActualQuantity.HasValue && i.ActualQuantity.Value != i.RequestedQuantity);

        if (actionUpper == "APPROVED")
        {
            bool requireRemarksOnVariance = bool.TryParse(_configuration["Approvals:RequireRemarksOnVariance"], out var req) && req;
            if (requireRemarksOnVariance && hasVariance && string.IsNullOrWhiteSpace(dto.Remarks))
            {
                throw new ArgumentException("Remarks are required when approving a request with quantity variance.");
            }
        }
        else // REJECTED
        {
            if (string.IsNullOrWhiteSpace(dto.Remarks) || dto.Remarks.Trim().Length < 5)
            {
                throw new ArgumentException("Remarks are required when rejecting a request (minimum 5 characters).");
            }
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var now = DateTime.UtcNow;

            // 1. Record approval history
            var approval = new ApprovalHistory
            {
                Id = Guid.NewGuid(),
                RequestId = requestId,
                ApprovedBy = currentUserId,
                Action = actionUpper,
                Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim(),
                CreatedAt = now
            };
            _db.ApprovalHistories.Add(approval);

            // 2. State transitions & notifications
            if (actionUpper == "APPROVED")
            {
                var ttlHours = _configuration.GetValue<int>("RequestExpiry:ReadyForGateTtlHours", 72);
                if (ttlHours <= 0) ttlHours = 72;
                request.ExpiresAt = now.AddHours(ttlHours);

                // FEFO Batch Reservation for OUT requests.
                // If stock is insufficient, AllocateFefoAsync throws ConflictException (409 INSUFFICIENT_STOCK).
                // That exception propagates here and the approval fails — no state change, no allocation created.
                // Gate is never reached unless a valid reservation exists for every item.
                if (request.RequestType == RequestType.Out)
                {
                    await _reservationService.AllocateFefoAsync(requestId, currentUserId, dto.OverrideReason);
                }

                // Step 1: PENDING_APPROVAL -> APPROVED
                await TransitionInternalAsync(request, RequestStatus.Approved, currentUserId, dto.Remarks ?? "Approved by manager");

                // Step 2: APPROVED -> READY_FOR_GATE
                await TransitionInternalAsync(request, RequestStatus.ReadyForGate, currentUserId, "Auto-advanced to READY_FOR_GATE");

                // Generate / Regenerate signed QR token with fresh nonce and request's expires_at
                var nonce = Guid.NewGuid().ToString("N")[..16];
                var signedToken = _qrTokenService.GenerateToken(request.Id, request.RequestNo, nonce, request.ExpiresAt.Value);
                var existingQr = await _db.QrCodes.FirstOrDefaultAsync(q => q.RequestId == requestId);
                if (existingQr != null)
                {
                    existingQr.QrValue = signedToken;
                    existingQr.TokenNonce = nonce;
                    existingQr.IsActive = true;
                    existingQr.CreatedAt = now;
                }
                else
                {
                    _db.QrCodes.Add(new QrCode
                    {
                        Id = Guid.NewGuid(),
                        RequestId = requestId,
                        QrValue = signedToken,
                        TokenNonce = nonce,
                        IsActive = true,
                        CreatedAt = now
                    });
                }

                // Notify Requester
                _db.Notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = request.RequestedBy,
                    Title = "Request Approved",
                    Message = $"Your request {request.RequestNo} has been approved and is ready for gate processing.",
                    NotificationType = "REQUEST_STATUS",
                    IsRead = false,
                    CreatedAt = now
                });

                // Notify GATE_OPERATOR users
                var gateOperators = await _db.Users
                    .Include(u => u.Roles)
                    .Where(u => u.IsActive && u.Roles.Any(r => r.Name == "GATE_OPERATOR"))
                    .ToListAsync();

                foreach (var op in gateOperators)
                {
                    _db.Notifications.Add(new Notification
                    {
                        Id = Guid.NewGuid(),
                        UserId = op.Id,
                        Title = "Request Ready for Gate",
                        Message = $"Request {request.RequestNo} is approved and ready for gate processing.",
                        NotificationType = "REQUEST_GATE",
                        IsRead = false,
                        CreatedAt = now
                    });
                }
            }
            else // REJECTED
            {
                // Release any active batch reservations on rejection
                await _reservationService.ReleaseAllocationsForRequestAsync(requestId, "REJECTED_APPROVAL");

                // Transition: PENDING_APPROVAL -> REJECTED_APPROVAL
                await TransitionInternalAsync(request, RequestStatus.RejectedApproval, currentUserId, dto.Remarks!.Trim());

                // Invalidate any active QR code
                var existingQr = await _db.QrCodes.FirstOrDefaultAsync(q => q.RequestId == requestId);
                if (existingQr != null)
                {
                    existingQr.IsActive = false;
                }

                // Notify Requester
                _db.Notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = request.RequestedBy,
                    Title = "Request Rejected by Manager",
                    Message = $"Your request {request.RequestNo} was rejected by manager: {dto.Remarks.Trim()}",
                    NotificationType = "REQUEST_STATUS",
                    IsRead = false,
                    CreatedAt = now
                });
            }

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            _logger.LogInformation("Approval submitted for {RequestNo}: {Action} by {UserId}",
                request.RequestNo, actionUpper, currentUserId);

            var auditAction = actionUpper == "APPROVED" ? "APPROVE_REQUEST" : "REJECT_REQUEST";
            await _audit.LogAsync(
                auditAction,
                "MaterialRequest",
                requestId,
                new { Status = RequestStatus.PendingApproval },
                new { Status = request.Status, Action = actionUpper, Remarks = dto.Remarks },
                currentUserId,
                ipAddress);

            return await GetMaterialRequestDtoAsync(requestId);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Error processing approval decision for request {RequestId}", requestId);
            throw;
        }
    }

    public async Task<PagedResult<ApprovalHistoryItemDto>> GetApprovalHistoryAsync(
        Guid currentUserId,
        bool isAdmin,
        ApprovalHistoryFilterParams filter)
    {
        var query = _db.ApprovalHistories
            .AsNoTracking()
            .Include(a => a.ApprovedByNavigation)
            .Include(a => a.Request)
                .ThenInclude(r => r.RequestedByNavigation)
            .Include(a => a.Request)
                .ThenInclude(r => r.RequestItems)
            .AsQueryable();

        if (!isAdmin)
        {
            query = query.Where(a => a.ApprovedBy == currentUserId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            var actionUpper = filter.Action.Trim().ToUpperInvariant();
            query = query.Where(a => a.Action == actionUpper);
        }

        if (filter.From.HasValue)
        {
            query = query.Where(a => a.CreatedAt >= filter.From.Value);
        }

        if (filter.To.HasValue)
        {
            query = query.Where(a => a.CreatedAt <= filter.To.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim().ToLower();
            query = query.Where(a =>
                a.Request.RequestNo.ToLower().Contains(s) ||
                a.Request.RequestedByNavigation.FullName.ToLower().Contains(s) ||
                a.ApprovedByNavigation.FullName.ToLower().Contains(s) ||
                (a.Remarks != null && a.Remarks.ToLower().Contains(s)));
        }

        query = query.OrderByDescending(a => a.CreatedAt);

        var totalCount = await query.CountAsync();
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        var rawItems = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var items = rawItems.Select(a => new ApprovalHistoryItemDto
        {
            Id = a.Id,
            RequestId = a.RequestId,
            RequestNo = a.Request.RequestNo,
            RequestType = a.Request.RequestType,
            RequestedByName = a.Request.RequestedByNavigation?.FullName ?? "",
            ApprovedBy = a.ApprovedBy,
            ApprovedByName = a.ApprovedByNavigation?.FullName ?? "",
            Action = a.Action,
            Remarks = a.Remarks,
            CreatedAt = a.CreatedAt,
            ItemCount = a.Request.RequestItems?.Count ?? 0,
            HasVariance = a.Request.RequestItems?.Any(i => i.ActualQuantity.HasValue && i.ActualQuantity.Value != i.RequestedQuantity) ?? false
        }).ToList();

        return new PagedResult<ApprovalHistoryItemDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<ApprovalSummaryDto> GetApprovalSummaryAsync(Guid currentUserId)
    {
        var pendingCount = await _db.MaterialRequests.CountAsync(r => r.Status == RequestStatus.PendingApproval);

        var today = DateTime.UtcNow.Date;
        var approvedToday = await _db.ApprovalHistories.CountAsync(a =>
            a.Action == "APPROVED" &&
            a.CreatedAt >= today);

        var rejectedToday = await _db.ApprovalHistories.CountAsync(a =>
            a.Action == "REJECTED" &&
            a.CreatedAt >= today);

        var pendingWaitTimes = await _db.MaterialRequests
            .AsNoTracking()
            .Include(r => r.Inspection)
            .Where(r => r.Status == RequestStatus.PendingApproval)
            .Select(r => r.Inspection != null ? r.Inspection.CheckedAt : (r.SubmittedAt ?? r.CreatedAt))
            .ToListAsync();

        double oldestPendingMinutes = 0;
        double avgWaitMinutes = 0;

        if (pendingWaitTimes.Count > 0)
        {
            var now = DateTime.UtcNow;
            var durations = pendingWaitTimes.Select(t => Math.Max(0, (now - t).TotalMinutes)).ToList();
            oldestPendingMinutes = Math.Round(durations.Max(), 1);
            avgWaitMinutes = Math.Round(durations.Average(), 1);
        }

        return new ApprovalSummaryDto
        {
            PendingCount = pendingCount,
            ApprovedToday = approvedToday,
            RejectedToday = rejectedToday,
            OldestPendingMinutes = oldestPendingMinutes,
            AvgWaitMinutes = avgWaitMinutes
        };
    }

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

        await Task.CompletedTask;
    }

    private async Task<MaterialRequestDto> GetMaterialRequestDtoAsync(Guid requestId)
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

        var items = request.RequestItems.OrderBy(i => i.CreatedAt).Select(i =>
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
                Remarks = i.Remarks,
                AvailableStock = request.RequestType == RequestType.Out ? currentStock : null,
                StockWarning = request.RequestType == RequestType.Out
                    && i.RequestedQuantity > currentStock
            };
        }).ToList();

        var history = request.StatusHistories
            .OrderBy(h => h.ChangedAt)
            .Select(h => new StatusHistoryDto
            {
                Id = h.Id,
                FromStatus = h.FromStatus,
                ToStatus = h.ToStatus,
                ChangedBy = h.ChangedBy,
                ChangedByName = h.ChangedByNavigation != null ? h.ChangedByNavigation.FullName : null,
                Comment = h.Comment,
                ChangedAt = h.ChangedAt
            }).ToList();

        InspectionDto? inspectionDto = null;
        if (request.Inspection != null)
        {
            inspectionDto = new InspectionDto
            {
                Id = request.Inspection.Id,
                RequestId = request.Inspection.RequestId,
                CheckedBy = request.Inspection.CheckedBy,
                CheckedByName = request.Inspection.CheckedByNavigation?.FullName ?? "",
                Result = request.Inspection.Result,
                Remarks = request.Inspection.Remarks,
                CheckedAt = request.Inspection.CheckedAt
            };
        }

        ApprovalDto? approvalDto = null;
        var latestApproval = request.ApprovalHistories?.OrderByDescending(a => a.CreatedAt).FirstOrDefault();
        if (latestApproval != null)
        {
            approvalDto = new ApprovalDto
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

        return new MaterialRequestDto
        {
            Id = request.Id,
            RequestNo = request.RequestNo,
            RequestType = request.RequestType,
            Status = request.Status,
            RequestedBy = request.RequestedBy,
            RequestedByName = request.RequestedByNavigation?.FullName ?? "",
            SupplierId = request.SupplierId,
            SupplierName = request.Supplier?.Name,
            VehicleId = request.VehicleId,
            VehicleNumber = request.Vehicle?.VehicleNumber,
            DriverId = request.DriverId,
            DriverName = request.Driver?.Name,
            Destination = request.Destination,
            Reason = request.Reason,
            RequestedAt = request.RequestedAt,
            SubmittedAt = request.SubmittedAt,
            CompletedAt = request.CompletedAt,
            CreatedAt = request.CreatedAt,
            UpdatedAt = request.UpdatedAt,
            RowVersion = request.RowVersion,
            QrValue = request.QrCode?.QrValue,
            Items = items,
            StatusHistory = history,
            Inspection = inspectionDto,
            Approval = approvalDto
        };
    }
}
