using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Checks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class CheckWorkflowService : ICheckWorkflowService
{
    private readonly AppDbContext _db;
    private readonly IAuditLogService _audit;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CheckWorkflowService> _logger;

    private static readonly Dictionary<string, HashSet<string>> AllowedTransitions = new()
    {
        [RequestStatus.PendingCheck] = new() { RequestStatus.Checked, RequestStatus.RejectedCheck, RequestStatus.Cancelled },
        [RequestStatus.Checked]      = new() { RequestStatus.PendingApproval, RequestStatus.Cancelled },
    };

    public CheckWorkflowService(
        AppDbContext db,
        IAuditLogService audit,
        IConfiguration configuration,
        ILogger<CheckWorkflowService> logger)
    {
        _db = db;
        _audit = audit;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<PagedResult<PendingCheckDto>> GetPendingChecksAsync(PendingCheckFilterParams filter)
    {
        var query = _db.MaterialRequests
            .AsNoTracking()
            .Include(r => r.RequestedByNavigation)
            .Include(r => r.Supplier)
            .Include(r => r.Vehicle)
            .Include(r => r.Driver)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
            .Where(r => r.Status == RequestStatus.PendingCheck);

        if (!string.IsNullOrWhiteSpace(filter.Type))
        {
            var typeUpper = filter.Type.Trim().ToUpperInvariant();
            query = query.Where(r => r.RequestType == typeUpper);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim().ToLower();
            query = query.Where(r =>
                r.RequestNo.ToLower().Contains(s) ||
                r.RequestedByNavigation.FullName.ToLower().Contains(s) ||
                (r.Supplier != null && r.Supplier.Name.ToLower().Contains(s)) ||
                (r.Destination != null && r.Destination.ToLower().Contains(s)) ||
                r.RequestItems.Any(i => i.Material.Name.ToLower().Contains(s) || i.Material.MaterialCode.ToLower().Contains(s)));
        }

        // Sort default: oldest submitted first
        query = query.OrderBy(r => r.SubmittedAt ?? r.CreatedAt).ThenBy(r => r.CreatedAt);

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
            var subAt = r.SubmittedAt ?? r.CreatedAt;
            var diff = now - subAt;
            var totalMinutes = Math.Max(0, diff.TotalMinutes);
            string waitStr = totalMinutes >= 60
                ? $"{(int)(totalMinutes / 60)}h {(int)(totalMinutes % 60)}m"
                : $"{(int)totalMinutes}m";

            return new PendingCheckDto
            {
                Id = r.Id,
                RequestNo = r.RequestNo,
                RequestType = r.RequestType,
                RequestedBy = r.RequestedBy,
                RequestedByName = r.RequestedByNavigation?.FullName ?? "",
                SubmittedAt = r.SubmittedAt,
                WaitingDuration = waitStr,
                WaitingMinutes = Math.Round(totalMinutes, 1),
                ItemCount = r.RequestItems.Count,
                SupplierName = r.Supplier?.Name,
                Destination = r.Destination,
                VehicleNumber = r.Vehicle?.VehicleNumber,
                DriverName = r.Driver?.Name
            };
        }).ToList();

        return new PagedResult<PendingCheckDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<CheckDetailDto> GetCheckDetailAsync(Guid requestId, Guid currentUserId, bool isAdmin)
    {
        var request = await _db.MaterialRequests
            .AsNoTracking()
            .Include(r => r.RequestedByNavigation)
            .Include(r => r.Supplier)
            .Include(r => r.Vehicle)
            .Include(r => r.Driver)
            .Include(r => r.Inspection)
                .ThenInclude(i => i!.CheckedByNavigation)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
                    .ThenInclude(m => m.Unit)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
                    .ThenInclude(m => m.StockRows)
            .FirstOrDefaultAsync(r => r.Id == requestId)
            ?? throw new KeyNotFoundException($"Request {requestId} not found.");

        // Segregation of duties: requester cannot inspect own request
        if (request.RequestedBy == currentUserId && !isAdmin)
        {
            throw new InvalidOperationException("Segregation of duties: You cannot inspect a request that you created.");
        }

        // Allowed only for PENDING_CHECK, or ones this user (or admin) already inspected
        bool isPendingCheck = request.Status == RequestStatus.PendingCheck;
        bool isAlreadyInspectedByMe = request.Inspection != null && (request.Inspection.CheckedBy == currentUserId || isAdmin);
        if (!isPendingCheck && !isAlreadyInspectedByMe)
        {
            throw new InvalidOperationException($"Request {request.RequestNo} is in status '{request.Status}' and cannot be inspected.");
        }

        var items = request.RequestItems.OrderBy(i => i.CreatedAt).Select(i =>
        {
            var currentStock = i.Material?.StockRows.Sum(s => s.Quantity) ?? 0m;
            return new CheckDetailItemDto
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

        InspectionDetailDto? inspectionDto = null;
        if (request.Inspection != null)
        {
            inspectionDto = new InspectionDetailDto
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

        return new CheckDetailDto
        {
            Id = request.Id,
            RequestNo = request.RequestNo,
            RequestType = request.RequestType,
            Status = request.Status,
            RequestedBy = request.RequestedBy,
            RequestedByName = request.RequestedByNavigation?.FullName ?? "",
            SupplierId = request.SupplierId,
            SupplierName = request.Supplier?.Name,
            Destination = request.Destination,
            VehicleId = request.VehicleId,
            VehicleNumber = request.Vehicle?.VehicleNumber,
            DriverId = request.DriverId,
            DriverName = request.Driver?.Name,
            Reason = request.Reason,
            RequestedAt = request.RequestedAt,
            SubmittedAt = request.SubmittedAt,
            RowVersion = request.RowVersion,
            Items = items,
            Inspection = inspectionDto
        };
    }

    public async Task<MaterialRequestDto> SubmitInspectionAsync(
        Guid requestId,
        SubmitInspectionDto dto,
        Guid currentUserId,
        string? ipAddress)
    {
        var request = await _db.MaterialRequests
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
            .Include(r => r.Inspection)
            .FirstOrDefaultAsync(r => r.Id == requestId)
            ?? throw new KeyNotFoundException($"Request {requestId} not found.");

        // Segregation of duties
        if (request.RequestedBy == currentUserId)
        {
            throw new InvalidOperationException("Segregation of duties: You cannot inspect a request that you created.");
        }

        // Status check
        if (request.Status != RequestStatus.PendingCheck)
        {
            throw new InvalidOperationException($"INVALID_TRANSITION: Request {request.RequestNo} is in status '{request.Status}', expected '{RequestStatus.PendingCheck}'.");
        }

        // Double submit check
        if (request.Inspection != null || await _db.Inspections.AnyAsync(i => i.RequestId == requestId))
        {
            throw new InvalidOperationException($"Request {request.RequestNo} has already been inspected.");
        }

        var resultUpper = dto.Result.Trim().ToUpperInvariant();
        if (resultUpper != "ACCEPTED" && resultUpper != "REJECTED" && resultUpper != "QUARANTINE")
        {
            throw new ArgumentException("Result must be 'ACCEPTED', 'REJECTED', or 'QUARANTINE'.");
        }

        var reqItemMap = request.RequestItems.ToDictionary(i => i.Id);

        if (resultUpper == "ACCEPTED" || resultUpper == "QUARANTINE")
        {
            // Must contain exactly all items
            if (dto.Items == null || dto.Items.Count != request.RequestItems.Count)
            {
                throw new ArgumentException("All request items must be included in the inspection.");
            }

            if (dto.Items.Select(i => i.RequestItemId).Distinct().Count() != dto.Items.Count)
            {
                throw new ArgumentException("Duplicate request items in submission.");
            }

            bool allowAbove = bool.TryParse(_configuration["Checks:AllowActualAboveRequested"], out var b) && b;
            decimal thresholdPercent = decimal.TryParse(_configuration["Checks:VarianceRemarksThresholdPercent"], out var tp) ? tp : 0m;

            bool anyPositive = false;

            foreach (var itemInput in dto.Items)
            {
                if (!reqItemMap.TryGetValue(itemInput.RequestItemId, out var reqItem))
                {
                    throw new ArgumentException($"Invalid request item ID '{itemInput.RequestItemId}'.");
                }

                if (!itemInput.ActualQuantity.HasValue || itemInput.ActualQuantity.Value < 0)
                {
                    throw new ArgumentException($"Actual quantity for '{reqItem.Material.Name}' must be non-negative.");
                }

                if (decimal.Round(itemInput.ActualQuantity.Value, 3) != itemInput.ActualQuantity.Value)
                {
                    throw new ArgumentException($"Actual quantity for '{reqItem.Material.Name}' cannot have more than 3 decimal places.");
                }

                if (itemInput.ActualQuantity.Value > 0)
                {
                    anyPositive = true;
                }

                if (!allowAbove && itemInput.ActualQuantity.Value > reqItem.RequestedQuantity)
                {
                    throw new ArgumentException($"Actual quantity ({itemInput.ActualQuantity.Value}) cannot exceed requested quantity ({reqItem.RequestedQuantity}) for material '{reqItem.Material.Name}'.");
                }

                // Quality checklist validation
                bool failedQuality = false;
                string qualityFailReason = "";

                if (itemInput.PackagingIntact.HasValue && !itemInput.PackagingIntact.Value)
                {
                    failedQuality = true;
                    qualityFailReason = "Packaging is damaged or compromised";
                }
                else if (itemInput.SmellAppearanceOk.HasValue && !itemInput.SmellAppearanceOk.Value)
                {
                    failedQuality = true;
                    qualityFailReason = "Smell or visual appearance check failed";
                }
                else if (itemInput.LabelLegible.HasValue && !itemInput.LabelLegible.Value)
                {
                    failedQuality = true;
                    qualityFailReason = "Label is missing or illegible";
                }

                // Cold/Frozen temperature check
                if (!failedQuality && itemInput.TemperatureCelsius.HasValue && reqItem.Material != null)
                {
                    if (string.Equals(reqItem.Material.StorageType, "COLD", StringComparison.OrdinalIgnoreCase))
                    {
                        if (itemInput.TemperatureCelsius.Value < -2m || itemInput.TemperatureCelsius.Value > 8m)
                        {
                            failedQuality = true;
                            qualityFailReason = $"Temperature {itemInput.TemperatureCelsius.Value}°C is out of allowable range (-2°C to 8°C) for COLD item";
                        }
                    }
                    else if (string.Equals(reqItem.Material.StorageType, "FROZEN", StringComparison.OrdinalIgnoreCase))
                    {
                        if (itemInput.TemperatureCelsius.Value > -10m)
                        {
                            failedQuality = true;
                            qualityFailReason = $"Temperature {itemInput.TemperatureCelsius.Value}°C is out of allowable range (<= -10°C) for FROZEN item";
                        }
                    }
                }

                // Perishable shelf life / expiry check
                if (!failedQuality && itemInput.ExpiryDate.HasValue && reqItem.Material != null && reqItem.Material.IsPerishable)
                {
                    var nowUtc = DateTime.UtcNow;
                    if (itemInput.ExpiryDate.Value <= nowUtc)
                    {
                        failedQuality = true;
                        qualityFailReason = $"Batch has already expired ({itemInput.ExpiryDate.Value:yyyy-MM-dd})";
                    }
                    else if (reqItem.Material.ShelfLifeDays.HasValue && reqItem.Material.ShelfLifeDays.Value > 0)
                    {
                        var totalShelf = (decimal)reqItem.Material.ShelfLifeDays.Value;
                        var remDays = (decimal)(itemInput.ExpiryDate.Value - nowUtc).TotalDays;
                        var remPct = Math.Round((remDays / totalShelf) * 100m, 2);
                        if (remPct < 70m)
                        {
                            failedQuality = true;
                            qualityFailReason = $"Remaining shelf-life is {remPct:F1}%, below minimum required 70%";
                        }
                    }
                }

                if (failedQuality && resultUpper == "ACCEPTED")
                {
                    throw new ArgumentException($"Item '{reqItem.Material?.Name ?? reqItem.MaterialId.ToString()}' failed quality check ({qualityFailReason}). Failed items cannot be ACCEPTED; must be REJECTED or QUARANTINE.");
                }
            }

            if (!anyPositive)
            {
                throw new ArgumentException("At least one item must have an actual quantity greater than zero to accept.");
            }

            foreach (var itemInput in dto.Items)
            {
                var reqItem = reqItemMap[itemInput.RequestItemId];
                var diff = Math.Abs(itemInput.ActualQuantity!.Value - reqItem.RequestedQuantity);
                var variancePct = reqItem.RequestedQuantity > 0 ? (diff / reqItem.RequestedQuantity) * 100m : 0m;
                if (variancePct > thresholdPercent && string.IsNullOrWhiteSpace(itemInput.Remarks))
                {
                    throw new ArgumentException($"Remarks are required for item '{reqItem.Material.Name}' due to quantity variance ({itemInput.ActualQuantity.Value} vs {reqItem.RequestedQuantity}).");
                }
            }
        }
        else // REJECTED
        {
            if (string.IsNullOrWhiteSpace(dto.Remarks) || dto.Remarks.Trim().Length < 5)
            {
                throw new ArgumentException("Remarks are required when rejecting an inspection (minimum 5 characters).");
            }

            if (dto.Items != null && dto.Items.Count > 0)
            {
                foreach (var itemInput in dto.Items)
                {
                    if (!reqItemMap.TryGetValue(itemInput.RequestItemId, out var reqItem))
                    {
                        throw new ArgumentException($"Invalid request item ID '{itemInput.RequestItemId}'.");
                    }
                    if (itemInput.ActualQuantity.HasValue)
                    {
                        if (itemInput.ActualQuantity.Value < 0)
                            throw new ArgumentException($"Actual quantity for '{reqItem.Material.Name}' must be non-negative.");
                        if (decimal.Round(itemInput.ActualQuantity.Value, 3) != itemInput.ActualQuantity.Value)
                            throw new ArgumentException($"Actual quantity for '{reqItem.Material.Name}' cannot have more than 3 decimal places.");
                    }
                }
            }
        }

        // Single database transaction
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var now = DateTime.UtcNow;

            // 1. Update items actual quantities
            if (dto.Items != null && dto.Items.Count > 0)
            {
                foreach (var itemInput in dto.Items)
                {
                    if (reqItemMap.TryGetValue(itemInput.RequestItemId, out var reqItem))
                    {
                        if (itemInput.ActualQuantity.HasValue)
                            reqItem.ActualQuantity = itemInput.ActualQuantity.Value;
                        if (!string.IsNullOrWhiteSpace(itemInput.Remarks))
                            reqItem.Remarks = itemInput.Remarks.Trim();
                    }
                }
            }

            // 2. Insert Inspection record
            var inspection = new Inspection
            {
                Id = Guid.NewGuid(),
                RequestId = requestId,
                CheckedBy = currentUserId,
                Result = resultUpper,
                Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim(),
                CheckedAt = now
            };
            _db.Inspections.Add(inspection);

            // 3. State transitions
            if (resultUpper == "ACCEPTED" || resultUpper == "QUARANTINE")
            {
                // Transition 1: PENDING_CHECK -> CHECKED
                var checkComment = resultUpper == "QUARANTINE"
                    ? (dto.Remarks ?? "Physical check placed on QUARANTINE")
                    : (dto.Remarks ?? "Physical check accepted");
                await TransitionInternalAsync(request, RequestStatus.Checked, currentUserId, checkComment);

                // Transition 2: CHECKED -> PENDING_APPROVAL
                var approvalComment = resultUpper == "QUARANTINE"
                    ? "Auto-moved to pending approval (QUARANTINED)"
                    : "Auto-moved to pending approval";
                await TransitionInternalAsync(request, RequestStatus.PendingApproval, null, approvalComment);

                // Notify MANAGERS
                var managers = await _db.Users
                    .Include(u => u.Roles)
                    .Where(u => u.IsActive && u.Roles.Any(r => r.Name == "MANAGER"))
                    .ToListAsync();

                foreach (var manager in managers)
                {
                    _db.Notifications.Add(new Notification
                    {
                        Id = Guid.NewGuid(),
                        UserId = manager.Id,
                        Title = resultUpper == "QUARANTINE" ? "Request Quarantined - Awaiting Approval" : "Request Awaiting Approval",
                        Message = resultUpper == "QUARANTINE"
                            ? $"Request {request.RequestNo} failed QC checks and placed in QUARANTINE, awaiting manager approval."
                            : $"Request {request.RequestNo} checked and awaiting approval",
                        NotificationType = "REQUEST_APPROVAL",
                        IsRead = false,
                        CreatedAt = now
                    });
                }

                // Notify requester
                _db.Notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = request.RequestedBy,
                    Title = resultUpper == "QUARANTINE" ? "Request Placed in Quarantine" : "Request Passed Physical Check",
                    Message = resultUpper == "QUARANTINE"
                        ? $"Your request {request.RequestNo} was placed in QUARANTINE during physical check."
                        : $"Your request {request.RequestNo} passed the physical check",
                    NotificationType = "REQUEST_STATUS",
                    IsRead = false,
                    CreatedAt = now
                });
            }
            else // REJECTED
            {
                // Transition: PENDING_CHECK -> REJECTED_CHECK
                await TransitionInternalAsync(request, RequestStatus.RejectedCheck, currentUserId, dto.Remarks);

                // Notify requester
                _db.Notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = request.RequestedBy,
                    Title = "Request Rejected in Physical Check",
                    Message = $"Your request {request.RequestNo} was rejected during physical check: {dto.Remarks}",
                    NotificationType = "REQUEST_STATUS",
                    IsRead = false,
                    CreatedAt = now
                });
            }

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            _logger.LogInformation("Inspection submitted for {RequestNo}: {Result} by {UserId}",
                request.RequestNo, resultUpper, currentUserId);

            string auditAction = resultUpper switch
            {
                "ACCEPTED" => "CHECK_ACCEPT",
                "QUARANTINE" => "CHECK_QUARANTINE",
                _ => "CHECK_REJECT"
            };

            await _audit.LogAsync(
                auditAction,
                "MaterialRequest",
                request.Id,
                new { Status = RequestStatus.PendingCheck },
                new { Status = request.Status, Result = resultUpper, Remarks = dto.Remarks },
                currentUserId,
                ipAddress);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }

        // Return refreshed DTO
        return await GetMaterialRequestDtoAsync(requestId);
    }

    public async Task<PagedResult<InspectionHistoryDto>> GetInspectionHistoryAsync(
        Guid currentUserId,
        InspectionHistoryFilterParams filter)
    {
        var query = _db.Inspections
            .AsNoTracking()
            .Include(i => i.Request)
                .ThenInclude(r => r.RequestedByNavigation)
            .Include(i => i.Request)
                .ThenInclude(r => r.RequestItems)
            .Where(i => i.CheckedBy == currentUserId);

        if (!string.IsNullOrWhiteSpace(filter.Result))
        {
            var resUpper = filter.Result.Trim().ToUpperInvariant();
            query = query.Where(i => i.Result == resUpper);
        }

        if (filter.From.HasValue)
        {
            query = query.Where(i => i.CheckedAt >= filter.From.Value);
        }

        if (filter.To.HasValue)
        {
            query = query.Where(i => i.CheckedAt <= filter.To.Value);
        }

        query = query.OrderByDescending(i => i.CheckedAt);

        var totalCount = await query.CountAsync();
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        var rawItems = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var items = rawItems.Select(i => new InspectionHistoryDto
        {
            Id = i.Id,
            RequestId = i.RequestId,
            RequestNo = i.Request?.RequestNo ?? "",
            RequestType = i.Request?.RequestType ?? "",
            RequestedByName = i.Request?.RequestedByNavigation?.FullName ?? "",
            Result = i.Result,
            Remarks = i.Remarks,
            CheckedAt = i.CheckedAt,
            ItemCount = i.Request?.RequestItems?.Count ?? 0
        }).ToList();

        return new PagedResult<InspectionHistoryDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<CheckSummaryDto> GetCheckSummaryAsync(Guid currentUserId)
    {
        var pendingNow = await _db.MaterialRequests.CountAsync(r => r.Status == RequestStatus.PendingCheck);

        var today = DateTime.UtcNow.Date;
        var acceptedToday = await _db.Inspections.CountAsync(i =>
            i.CheckedBy == currentUserId &&
            i.Result == "ACCEPTED" &&
            i.CheckedAt >= today);

        var rejectedToday = await _db.Inspections.CountAsync(i =>
            i.CheckedBy == currentUserId &&
            i.Result == "REJECTED" &&
            i.CheckedAt >= today);

        var pendingSubmissions = await _db.MaterialRequests
            .AsNoTracking()
            .Where(r => r.Status == RequestStatus.PendingCheck)
            .Select(r => r.SubmittedAt ?? r.CreatedAt)
            .ToListAsync();

        string avgWaitingTime = "0m";
        if (pendingSubmissions.Count > 0)
        {
            var now = DateTime.UtcNow;
            var totalMinutes = pendingSubmissions.Sum(s => (now - s).TotalMinutes);
            var avgMins = Math.Max(0, (int)(totalMinutes / pendingSubmissions.Count));
            avgWaitingTime = avgMins >= 60 ? $"{avgMins / 60}h {avgMins % 60}m" : $"{avgMins}m";
        }

        return new CheckSummaryDto
        {
            PendingNow = pendingNow,
            AcceptedToday = acceptedToday,
            RejectedToday = rejectedToday,
            AverageWaitingTime = avgWaitingTime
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
                ChangedByName = h.ChangedByNavigation != null
                    ? $"{h.ChangedByNavigation.FullName}" : null,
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
            Inspection = inspectionDto
        };
    }
}
