using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Gate;
using FactoryMms.Application.DTOs.Requests;
using FactoryMms.Application.Interfaces;
using FactoryMms.Domain.Entities;
using FactoryMms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class GateWorkflowService : IGateWorkflowService
{
    private readonly AppDbContext _db;
    private readonly IAuditLogService _audit;
    private readonly IQrCodeService _qrCodeService;
    private readonly IQrTokenService _qrTokenService;
    private readonly IBatchReservationService _reservationService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<GateWorkflowService> _logger;

    private static readonly Dictionary<string, HashSet<string>> AllowedTransitions = new()
    {
        [RequestStatus.ReadyForGate] = new() { RequestStatus.Completed, RequestStatus.PendingApproval, RequestStatus.Cancelled }
    };

    public GateWorkflowService(
        AppDbContext db,
        IAuditLogService audit,
        IQrCodeService qrCodeService,
        IQrTokenService qrTokenService,
        IBatchReservationService reservationService,
        IConfiguration configuration,
        ILogger<GateWorkflowService> logger)
    {
        _db = db;
        _audit = audit;
        _qrCodeService = qrCodeService;
        _qrTokenService = qrTokenService;
        _reservationService = reservationService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<GateLookupResponseDto> LookupByRequestNoAsync(string requestNo)
    {
        var normalizedNo = (requestNo ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedNo))
            throw new KeyNotFoundException("Request number not found.");

        MaterialRequest? request = null;

        // If input contains dot, it's a signed QR token
        if (normalizedNo.Contains('.'))
        {
            var val = _qrTokenService.ValidateToken(normalizedNo);
            if (!val.IsValid)
            {
                throw new ArgumentException(val.ErrorMessage ?? "Invalid QR token.");
            }

            if (val.RequestId.HasValue)
            {
                request = await _db.MaterialRequests
                    .AsNoTracking()
                    .Include(r => r.RequestedByNavigation)
                    .Include(r => r.Supplier)
                    .Include(r => r.Vehicle)
                    .Include(r => r.Driver)
                    .Include(r => r.GateTransaction)
                        .ThenInclude(g => g!.GateOperator)
                    .Include(r => r.ApprovalHistories)
                        .ThenInclude(a => a.ApprovedByNavigation)
                    .Include(r => r.RequestItems)
                        .ThenInclude(i => i.Material)
                            .ThenInclude(m => m.Unit)
                    .Include(r => r.RequestItems)
                        .ThenInclude(i => i.Material)
                            .ThenInclude(m => m.StockRows)
                    .Include(r => r.RequestItems)
                        .ThenInclude(i => i.BatchAllocations)
                            .ThenInclude(ba => ba.Batch)
                    .Include(r => r.RequestItems)
                        .ThenInclude(i => i.BatchAllocations)
                            .ThenInclude(ba => ba.Location)
                    .Include(r => r.QrCode)
                    .FirstOrDefaultAsync(r => r.Id == val.RequestId.Value);
            }

            if (request == null && !string.IsNullOrWhiteSpace(val.RequestNo))
            {
                request = await _db.MaterialRequests
                    .AsNoTracking()
                    .Include(r => r.RequestedByNavigation)
                    .Include(r => r.Supplier)
                    .Include(r => r.Vehicle)
                    .Include(r => r.Driver)
                    .Include(r => r.GateTransaction)
                        .ThenInclude(g => g!.GateOperator)
                    .Include(r => r.ApprovalHistories)
                        .ThenInclude(a => a.ApprovedByNavigation)
                    .Include(r => r.RequestItems)
                        .ThenInclude(i => i.Material)
                            .ThenInclude(m => m.Unit)
                    .Include(r => r.RequestItems)
                        .ThenInclude(i => i.Material)
                            .ThenInclude(m => m.StockRows)
                    .Include(r => r.RequestItems)
                        .ThenInclude(i => i.BatchAllocations)
                            .ThenInclude(ba => ba.Batch)
                    .Include(r => r.RequestItems)
                        .ThenInclude(i => i.BatchAllocations)
                            .ThenInclude(ba => ba.Location)
                    .Include(r => r.QrCode)
                    .FirstOrDefaultAsync(r => r.RequestNo.ToUpper() == val.RequestNo.ToUpper());
            }

            if (request == null)
                throw new KeyNotFoundException("Request not found for QR token.");

            if (request.QrCode != null)
            {
                if (!request.QrCode.IsActive)
                    throw new InvalidOperationException("QR code has been invalidated or expired. Please obtain a fresh QR pass.");
                if (val.Nonce != null && request.QrCode.TokenNonce != val.Nonce)
                    throw new InvalidOperationException("QR code token has been superseded by a newer pass.");
            }
        }
        else
        {
            // Manual lookup by request number
            request = await _db.MaterialRequests
                .AsNoTracking()
                .Include(r => r.RequestedByNavigation)
                .Include(r => r.Supplier)
                .Include(r => r.Vehicle)
                .Include(r => r.Driver)
                .Include(r => r.GateTransaction)
                    .ThenInclude(g => g!.GateOperator)
                .Include(r => r.ApprovalHistories)
                    .ThenInclude(a => a.ApprovedByNavigation)
                .Include(r => r.RequestItems)
                    .ThenInclude(i => i.Material)
                        .ThenInclude(m => m.Unit)
                .Include(r => r.RequestItems)
                    .ThenInclude(i => i.Material)
                        .ThenInclude(m => m.StockRows)
                .Include(r => r.RequestItems)
                    .ThenInclude(i => i.BatchAllocations)
                        .ThenInclude(ba => ba.Batch)
                .Include(r => r.RequestItems)
                    .ThenInclude(i => i.BatchAllocations)
                        .ThenInclude(ba => ba.Location)
                .Include(r => r.QrCode)
                .FirstOrDefaultAsync(r => r.RequestNo.ToUpper() == normalizedNo);
        }

        if (request == null)
            throw new KeyNotFoundException($"Request number '{normalizedNo}' not found.");

        var response = new GateLookupResponseDto
        {
            RequestNo = request.RequestNo,
            Type = request.RequestType,
            Status = request.Status,
            RowVersion = request.RowVersion,
            RequestId = request.Id
        };

        // Determine action and block reasons
        switch (request.Status)
        {
            case RequestStatus.ReadyForGate:
                response.AllowedAction = request.RequestType == RequestType.In ? "CONFIRM_IN" : "CONFIRM_OUT";
                response.BlockReason = null;
                PopulateFullDetails(response, request);
                break;

            case RequestStatus.Completed:
                response.AllowedAction = "NONE";
                response.BlockReason = new GateBlockReasonDto
                {
                    Code = "ALREADY_COMPLETED",
                    Message = $"Request was completed at {request.CompletedAt:yyyy-MM-dd HH:mm:ss} UTC."
                };
                PopulateFullDetails(response, request);
                break;

            case RequestStatus.RejectedCheck:
            case RequestStatus.RejectedApproval:
                response.AllowedAction = "NONE";
                response.BlockReason = new GateBlockReasonDto
                {
                    Code = "REJECTED",
                    Message = $"Request was rejected ({request.Status})."
                };
                break;

            case RequestStatus.Cancelled:
                response.AllowedAction = "NONE";
                response.BlockReason = new GateBlockReasonDto
                {
                    Code = "CANCELLED",
                    Message = "Request has been cancelled."
                };
                break;

            default:
                response.AllowedAction = "NONE";
                response.BlockReason = new GateBlockReasonDto
                {
                    Code = "NOT_READY",
                    Message = $"Request is currently in status '{request.Status}'."
                };
                break;
        }

        return response;
    }

    private static void PopulateFullDetails(GateLookupResponseDto response, MaterialRequest request)
    {
        response.RequesterId = request.RequestedBy;
        response.RequesterName = request.RequestedByNavigation?.FullName ?? "";
        response.SupplierName = request.Supplier?.Name;
        response.Destination = request.Destination;
        response.VehicleNumber = request.Vehicle?.VehicleNumber;
        response.DriverName = request.Driver?.Name;
        response.Reason = request.Reason;
        response.RequestedAt = request.RequestedAt;
        response.CompletedAt = request.CompletedAt;

        var latestApproval = request.ApprovalHistories?
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefault();

        if (latestApproval != null)
        {
            response.ApprovedAt = latestApproval.CreatedAt;
            response.ApprovalSummary = new GateApprovalSummaryDto
            {
                ApproverName = latestApproval.ApprovedByNavigation?.FullName ?? "",
                Action = latestApproval.Action,
                Remarks = latestApproval.Remarks,
                ApprovedAt = latestApproval.CreatedAt
            };
        }

        if (request.GateTransaction != null)
        {
            response.GateTransaction = new GateTransactionDetailDto
            {
                Id = request.GateTransaction.Id,
                OperatorName = request.GateTransaction.GateOperator?.FullName ?? "",
                ScanMethod = request.GateTransaction.ScanMethod ?? "MANUAL",
                VehicleNumber = request.GateTransaction.VehicleNumber,
                DriverName = request.GateTransaction.DriverName,
                ConfirmedAt = request.GateTransaction.ConfirmedAt,
                Remarks = request.GateTransaction.Remarks
            };
        }

        response.Items = request.RequestItems.OrderBy(i => i.CreatedAt).Select(i =>
        {
            var approvedQty = i.ActualQuantity ?? i.RequestedQuantity;
            var currentStock = i.Material?.StockRows.Sum(s => s.Quantity) ?? 0m;
            var isSufficient = request.RequestType == RequestType.In || currentStock >= approvedQty;

            return new GateLookupItemDto
            {
                RequestItemId = i.Id,
                MaterialId = i.MaterialId,
                MaterialCode = i.Material?.MaterialCode ?? "",
                MaterialName = i.Material?.Name ?? "",
                UnitAbbreviation = i.Material?.Unit?.Abbreviation ?? "",
                RequestedQuantity = i.RequestedQuantity,
                ApprovedQuantity = approvedQty,
                ConfirmedQuantity = i.ConfirmedQuantity,
                AvailableStock = request.RequestType == RequestType.Out ? currentStock : null,
                StockSufficient = isSufficient,
                AllocatedBatches = i.BatchAllocations
                    .Where(ba => ba.Status == "ACTIVE")
                    .OrderBy(ba => ba.Batch.ExpiryDate ?? DateTime.MaxValue)
                    .ThenBy(ba => ba.Batch.CreatedAt)
                    .Select(ba => new GateAllocatedBatchDto
                    {
                        AllocationId = ba.Id,
                        BatchId = ba.BatchId,
                        BatchNo = ba.Batch.BatchNo,
                        ManufacturedDate = ba.Batch.ManufacturedDate,
                        ExpiryDate = ba.Batch.ExpiryDate,
                        StorageLocationCode = ba.Location?.Code,
                        StorageLocationName = ba.Location?.Name,
                        AllocatedQuantity = ba.Quantity
                    }).ToList()
            };
        }).ToList();
    }

    public async Task<ConfirmGateResultDto> ConfirmAsync(ConfirmGateDto dto, Guid gateOperatorId, string? ipAddress)
    {
        var normalizedNo = (dto.RequestNo ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedNo))
            throw new KeyNotFoundException("Request number not found.");

        // Preliminary load without lock for validation
        var initialRequest = await _db.MaterialRequests
            .Include(r => r.Vehicle)
            .Include(r => r.Driver)
            .Include(r => r.RequestItems)
                .ThenInclude(i => i.Material)
            .FirstOrDefaultAsync(r => r.RequestNo.ToUpper() == normalizedNo);

        if (initialRequest == null)
            throw new KeyNotFoundException($"Request number '{normalizedNo}' not found.");

        // Segregation of duties: operator cannot confirm own request
        if (initialRequest.RequestedBy == gateOperatorId)
            throw new UnauthorizedAccessException("Segregation of duties: A gate operator cannot confirm a request they created.");

        // Status check
        if (initialRequest.Status != RequestStatus.ReadyForGate)
        {
            var blockReason = initialRequest.Status == RequestStatus.Completed ? "ALREADY_COMPLETED" : initialRequest.Status;
            throw new InvalidOperationException($"INVALID_TRANSITION: Request is in status '{initialRequest.Status}', expected '{RequestStatus.ReadyForGate}'. ({blockReason})");
        }

        // Concurrency token check
        if (initialRequest.RowVersion != dto.RowVersion)
            throw new InvalidOperationException("The request was modified by another transaction. RowVersion mismatch.");

        // Validate items match exactly
        if (dto.Items == null || dto.Items.Count == 0)
            throw new ArgumentException("At least one item must be submitted for confirmation.");

        var reqItemMap = initialRequest.RequestItems.ToDictionary(i => i.Id);
        if (dto.Items.Count != initialRequest.RequestItems.Count ||
            dto.Items.Any(i => !reqItemMap.ContainsKey(i.RequestItemId)) ||
            dto.Items.Select(i => i.RequestItemId).Distinct().Count() != dto.Items.Count)
        {
            throw new ArgumentException("Items must contain exactly the request's items without missing, extra, duplicate, or foreign IDs.");
        }

        // Validate quantities
        bool anyPositive = false;
        bool lowerQuantityExists = false;

        foreach (var itemDto in dto.Items)
        {
            var reqItem = reqItemMap[itemDto.RequestItemId];
            var approvedQty = reqItem.ActualQuantity ?? reqItem.RequestedQuantity;

            if (itemDto.ConfirmedQuantity < 0)
                throw new ArgumentException($"Confirmed quantity cannot be negative for material '{reqItem.Material?.Name}'.");

            if (decimal.Round(itemDto.ConfirmedQuantity, 3) != itemDto.ConfirmedQuantity)
                throw new ArgumentException($"Confirmed quantity cannot have more than 3 decimal places for material '{reqItem.Material?.Name}'.");

            if (itemDto.ConfirmedQuantity > approvedQty)
                throw new ArgumentException($"Confirmed quantity ({itemDto.ConfirmedQuantity:F3}) cannot exceed approved quantity ({approvedQty:F3}) for material '{reqItem.Material?.Name}'.");

            if (itemDto.ConfirmedQuantity > 0)
                anyPositive = true;

            if (itemDto.ConfirmedQuantity < approvedQty)
                lowerQuantityExists = true;
        }

        if (!anyPositive)
            throw new ArgumentException("At least one item must have a confirmed quantity greater than zero.");

        if (lowerQuantityExists && string.IsNullOrWhiteSpace(dto.Remarks))
            throw new ArgumentException("Remarks are required when confirmed quantity is lower than the approved quantity.");

        // Check vehicle / driver mismatch
        var reqVehicle = initialRequest.Vehicle?.VehicleNumber;
        var reqDriver = initialRequest.Driver?.Name;
        bool vehicleMismatch = !string.IsNullOrWhiteSpace(dto.VehicleNumber) &&
                               !string.Equals(dto.VehicleNumber.Trim(), reqVehicle?.Trim(), StringComparison.OrdinalIgnoreCase);
        bool driverMismatch = !string.IsNullOrWhiteSpace(dto.DriverName) &&
                             !string.Equals(dto.DriverName.Trim(), reqDriver?.Trim(), StringComparison.OrdinalIgnoreCase);

        if ((vehicleMismatch || driverMismatch) && string.IsNullOrWhiteSpace(dto.Remarks))
            throw new ArgumentException("Remarks are required when vehicle number or driver name differs from the approved request.");

        // ATOMIC CONFIRMATION with ONE DB Transaction
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            // 1. Lock the request row
            await _db.Database.ExecuteSqlRawAsync(
                "SELECT id FROM public.material_requests WHERE id = {0} FOR UPDATE;", initialRequest.Id);

            var lockedRequest = await _db.MaterialRequests
                .Include(r => r.Vehicle)
                .Include(r => r.Driver)
                .Include(r => r.Inspection)
                .Include(r => r.RequestItems)
                    .ThenInclude(i => i.Material)
                        .ThenInclude(m => m.StockRows)
                .FirstOrDefaultAsync(r => r.Id == initialRequest.Id)
                ?? throw new KeyNotFoundException("Request not found during locking.");

            // Re-verify status and rowVersion under lock
            if (lockedRequest.Status != RequestStatus.ReadyForGate)
                throw new InvalidOperationException($"INVALID_TRANSITION: Request is in status '{lockedRequest.Status}', expected '{RequestStatus.ReadyForGate}'.");

            if (lockedRequest.RowVersion != dto.RowVersion)
                throw new InvalidOperationException("The request was modified by another transaction. RowVersion mismatch.");

            if (lockedRequest.RequestedBy == gateOperatorId)
                throw new UnauthorizedAccessException("Segregation of duties: A gate operator cannot confirm a request they created.");

            // 2. Material-level check for OUT requests
            var itemDtoMap = dto.Items.ToDictionary(i => i.RequestItemId, i => i.ConfirmedQuantity);

            if (lockedRequest.RequestType == RequestType.Out)
            {
                var shortages = new List<string>();
                foreach (var item in lockedRequest.RequestItems)
                {
                    var confirmedQty = itemDtoMap[item.Id];
                    if (confirmedQty > 0)
                    {
                        // Sum active FEFO pre-allocations for this item.
                        // Active allocations cover stock that was reserved (and locked) at approval time.
                        // Including them in the available calculation lets items whose allocated batch has
                        // since expired pass through this check and reach the per-batch expiry path below,
                        // which correctly reverts the request to PENDING_APPROVAL and notifies the manager.
                        var activeAllocSum = await _db.RequestItemBatchAllocations
                            .Where(a => a.RequestItemId == item.Id && a.Status == "ACTIVE")
                            .SumAsync(a => (decimal?)a.Quantity) ?? 0m;

                        var available = await _db.InventoryStocks
                            .AsNoTracking()
                            .Include(s => s.Batch)
                            .Where(s => s.MaterialId == item.MaterialId &&
                                        (s.Batch.Status == "AVAILABLE" || s.Batch.Status == "LEGACY"))
                            .SumAsync(s => s.Quantity);

                        if (confirmedQty > available + activeAllocSum)
                        {
                            shortages.Add($"'{item.Material?.Name}' ({item.Material?.MaterialCode}): required {confirmedQty:F3}, available {available:F3}");
                        }
                    }
                }

                if (shortages.Count > 0)
                {
                    throw new InvalidOperationException($"INSUFFICIENT_STOCK: Insufficient stock for outgoing items: {string.Join("; ", shortages)}");
                }
            }

            // 3.5 Gate variance tolerance check
            var varianceEnabled = _configuration.GetValue<bool>("GateVariance:Enabled", true);
            var defaultWeightTol = _configuration.GetValue<decimal>("GateVariance:DefaultWeightVolumeTolerancePct", 2.0m);
            var defaultCountedTol = _configuration.GetValue<decimal>("GateVariance:DefaultCountedTolerancePct", 0.0m);

            var variances = new List<GateVarianceItemDto>();

            if (varianceEnabled)
            {
                foreach (var item in lockedRequest.RequestItems)
                {
                    var checkerQty = item.ActualQuantity ?? item.RequestedQuantity;
                    var gateQty = itemDtoMap[item.Id];

                    decimal tolPct;
                    if (item.Material?.GateVarianceTolerancePct.HasValue == true)
                    {
                        tolPct = item.Material.GateVarianceTolerancePct.Value;
                    }
                    else if (item.Material?.Unit?.UnitType == "WEIGHT_VOLUME")
                    {
                        tolPct = defaultWeightTol;
                    }
                    else
                    {
                        tolPct = defaultCountedTol;
                    }

                    decimal varPct;
                    if (checkerQty == 0)
                    {
                        varPct = gateQty == 0 ? 0m : 100m;
                    }
                    else
                    {
                        varPct = Math.Round(Math.Abs(gateQty - checkerQty) / checkerQty * 100m, 2);
                    }

                    if (varPct > tolPct)
                    {
                        variances.Add(new GateVarianceItemDto
                        {
                            MaterialId = item.MaterialId,
                            MaterialCode = item.Material?.MaterialCode ?? "",
                            MaterialName = item.Material?.Name ?? "",
                            CheckerQuantity = checkerQty,
                            GateQuantity = gateQty,
                            VariancePercent = varPct,
                            AllowedTolerancePercent = tolPct
                        });
                    }
                }
            }

            if (variances.Count > 0)
            {
                var varianceDetails = string.Join("; ", variances.Select(v => $"{v.MaterialCode}: checker={v.CheckerQuantity}, gate={v.GateQuantity} (var={v.VariancePercent}%, tol={v.AllowedTolerancePercent}%)"));
                var varianceNow = DateTime.UtcNow;

                lockedRequest.GateVarianceRemarks = $"Gate variance exceeded tolerance: {varianceDetails}";
                lockedRequest.Status = RequestStatus.PendingApproval;
                lockedRequest.UpdatedAt = varianceNow;
                lockedRequest.RowVersion++;

                _db.RequestStatusHistories.Add(new RequestStatusHistory
                {
                    Id = Guid.NewGuid(),
                    RequestId = lockedRequest.Id,
                    FromStatus = RequestStatus.ReadyForGate,
                    ToStatus = RequestStatus.PendingApproval,
                    ChangedBy = gateOperatorId,
                    Comment = $"Reverted to PENDING_APPROVAL due to gate variance: {varianceDetails}",
                    ChangedAt = varianceNow
                });

                var qrCode = await _db.QrCodes.FirstOrDefaultAsync(q => q.RequestId == lockedRequest.Id);
                if (qrCode != null)
                {
                    qrCode.IsActive = false;
                }

                _db.AuditLogs.Add(new AuditLog
                {
                    Id = Guid.NewGuid(),
                    UserId = gateOperatorId,
                    Action = "GATE_VARIANCE_REVERT",
                    EntityName = "MaterialRequest",
                    EntityId = lockedRequest.Id,
                    NewValues = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        message = $"Request reverted from READY_FOR_GATE to PENDING_APPROVAL due to gate variance: {varianceDetails}",
                        varianceDetails = varianceDetails
                    }),
                    CreatedAt = varianceNow
                });

                await _db.SaveChangesAsync();
                await tx.CommitAsync();

                // Post-commit notifications
                var managerRole = await _db.Roles.Include(r => r.Users).FirstOrDefaultAsync(r => r.Name == "MANAGER");
                if (managerRole != null)
                {
                    foreach (var mgr in managerRole.Users.Where(u => u.IsActive))
                    {
                        _db.Notifications.Add(new Notification
                        {
                            Id = Guid.NewGuid(),
                            UserId = mgr.Id,
                            Title = "Request Returned for Re-Approval (Gate Variance)",
                            Message = $"Request {lockedRequest.RequestNo} was returned to PENDING_APPROVAL due to quantity variance at the gate: {varianceDetails}",
                            NotificationType = "GATE_VARIANCE",
                            IsRead = false,
                            CreatedAt = varianceNow
                        });
                    }
                }

                _db.Notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = lockedRequest.RequestedBy,
                    Title = "Request Returned to Manager",
                    Message = $"Your request {lockedRequest.RequestNo} had quantity variance at the gate and has been returned to manager for re-approval.",
                    NotificationType = "GATE_VARIANCE",
                    IsRead = false,
                    CreatedAt = varianceNow
                });

                // Release active batch allocations on gate variance revert
                await _reservationService.ReleaseAllocationsForRequestAsync(lockedRequest.Id, "GATE_VARIANCE_REVERT");

                await _db.SaveChangesAsync();

                throw new FactoryMms.Application.Exceptions.GateVarianceException(new GateVarianceResultDto
                {
                    Error = "Gate variance exceeds allowed tolerance",
                    RequestStatus = RequestStatus.PendingApproval,
                    Message = "Request has been reverted to PENDING_APPROVAL and sent back to manager for re-approval.",
                    Variances = variances
                });
            }

            // 4. Update items, write gate_transactions, write inventory_transactions, update inventory_stock
            var now = DateTime.UtcNow;
            var stockChanges = new List<ConfirmedItemStockResultDto>();
            var lowStockMaterials = new List<(Material Material, decimal NewStock)>();

            foreach (var item in lockedRequest.RequestItems)
            {
                var confirmedQty = itemDtoMap[item.Id];
                item.ConfirmedQuantity = confirmedQty;

                if (confirmedQty > 0)
                {
                    decimal stockBefore;
                    decimal stockAfter;

                    if (lockedRequest.RequestType == RequestType.In)
                    {
                        var itemDto = dto.Items?.FirstOrDefault(i => i.RequestItemId == item.Id);

                        // Validate perishable requirements
                        if (item.Material != null && item.Material.IsPerishable)
                        {
                            if (string.IsNullOrWhiteSpace(itemDto?.BatchNo))
                            {
                                throw new ArgumentException($"Perishable material '{item.Material.Name}' ({item.Material.MaterialCode}) requires a batch number at gate confirmation.");
                            }

                            if (!itemDto.ExpiryDate.HasValue)
                            {
                                throw new ArgumentException($"Perishable material '{item.Material.Name}' ({item.Material.MaterialCode}) requires an expiry date at gate confirmation.");
                            }

                            var expiry = itemDto.ExpiryDate.Value;
                            if (expiry <= now)
                            {
                                throw new ArgumentException($"Material '{item.Material.Name}' batch has expired ({expiry:yyyy-MM-dd}). Already-expired items cannot be received.");
                            }

                            if (item.Material.ShelfLifeDays.HasValue && item.Material.ShelfLifeDays.Value > 0)
                            {
                                var totalShelfDays = (decimal)item.Material.ShelfLifeDays.Value;
                                var remainingDays = (decimal)(expiry - now).TotalDays;
                                var remainingPct = Math.Round((remainingDays / totalShelfDays) * 100m, 2);
                                if (remainingPct < 70m)
                                {
                                    throw new ArgumentException($"Material '{item.Material.Name}' remaining shelf-life is {remainingPct:F1}%, which is below the minimum required 70%. Batch cannot be received.");
                                }
                            }
                        }

                        // Storage Location validation/assignment
                        Guid? locationId = itemDto?.StorageLocationId;
                        if (locationId.HasValue)
                        {
                            var loc = await _db.StorageLocations.FirstOrDefaultAsync(l => l.Id == locationId.Value && l.IsActive);
                            if (loc == null)
                            {
                                throw new ArgumentException($"Storage location '{locationId.Value}' was not found or is inactive.");
                            }
                            if (!string.IsNullOrEmpty(item.Material?.StorageType) &&
                                !string.Equals(loc.StorageType, item.Material.StorageType, StringComparison.OrdinalIgnoreCase))
                            {
                                throw new ArgumentException($"Storage location '{loc.Name}' ({loc.StorageType}) does not match material storage requirement '{item.Material.StorageType}'.");
                            }
                        }
                        else
                        {
                            var defaultLoc = await _db.StorageLocations
                                .Where(l => l.IsActive && l.StorageType == (item.Material != null ? item.Material.StorageType : "DRY"))
                                .OrderBy(l => l.Code)
                                .FirstOrDefaultAsync();
                            if (defaultLoc != null)
                            {
                                locationId = defaultLoc.Id;
                            }
                        }

                        // Determine batch status
                        var batchStatus = "AVAILABLE";
                        if (lockedRequest.Inspection != null &&
                            (lockedRequest.Inspection.Result == "QUARANTINE" || lockedRequest.Inspection.Result == "HOLD"))
                        {
                            batchStatus = "QUARANTINE";
                        }

                        // Batch Number
                        var batchNo = !string.IsNullOrWhiteSpace(itemDto?.BatchNo)
                            ? itemDto.BatchNo.Trim()
                            : $"BATCH-{lockedRequest.RequestNo}-{item.Id.ToString().Substring(0, 6)}";

                        // Expiry Date
                        DateTime? expiryDate = itemDto?.ExpiryDate;
                        if (!expiryDate.HasValue && item.Material?.ShelfLifeDays.HasValue == true && item.Material.ShelfLifeDays.Value > 0)
                        {
                            expiryDate = now.AddDays(item.Material.ShelfLifeDays.Value);
                        }

                        // Capture total material stock BEFORE this IN (sum across all existing batch rows)
                        stockBefore = await _db.InventoryStocks
                            .Where(s => s.MaterialId == item.MaterialId)
                            .SumAsync(s => s.Quantity);

                        var batch = new MaterialBatch
                        {
                            Id = Guid.NewGuid(),
                            MaterialId = item.MaterialId,
                            BatchNo = batchNo,
                            SupplierBatchRef = itemDto?.SupplierBatchRef?.Trim(),
                            Status = batchStatus,
                            ManufacturedDate = itemDto?.ManufacturedDate ?? now,
                            ExpiryDate = expiryDate,
                            SourceRequestId = lockedRequest.Id,
                            CreatedAt = now,
                            UpdatedAt = now
                        };
                        _db.MaterialBatches.Add(batch);

                        var stock = new InventoryStock
                        {
                            Id = Guid.NewGuid(),
                            MaterialId = item.MaterialId,
                            BatchId = batch.Id,
                            LocationId = locationId,
                            Quantity = confirmedQty,
                            UpdatedAt = now
                        };
                        _db.InventoryStocks.Add(stock);

                        stockAfter = stockBefore + confirmedQty;

                        // Ledger row for IN: records per-(material, batch, location) stock movement
                        var inTx = new InventoryTransaction
                        {
                            Id = Guid.NewGuid(),
                            MaterialId = item.MaterialId,
                            BatchId = batch.Id,
                            LocationId = stock.LocationId,
                            RequestId = lockedRequest.Id,
                            TransactionType = lockedRequest.RequestType,
                            Quantity = confirmedQty,
                            QuantityBefore = 0m,
                            QuantityAfter = confirmedQty,
                            PerformedBy = gateOperatorId,
                            CreatedAt = now
                        };
                        _db.InventoryTransactions.Add(inTx);
                    }
                    else // OUT
                    {
                        // Lock inventory_stock rows for this material within the transaction so that
                        // concurrent gate confirmations serialize here, preserving QuantityBefore chain integrity.
                        await _db.Database.ExecuteSqlRawAsync(
                            "SELECT id FROM inventory_stock WHERE material_id = {0} FOR UPDATE",
                            item.MaterialId);

                        // Capture total material stock BEFORE this OUT (post-lock, so value is serialized)
                        stockBefore = await _db.InventoryStocks
                            .AsNoTracking()
                            .Where(s => s.MaterialId == item.MaterialId)
                            .SumAsync(s => s.Quantity);

                        stockAfter = stockBefore - confirmedQty;

                        // Phase B2: Consume from ACTIVE allocated batches
                        var activeAllocs = await _db.RequestItemBatchAllocations
                            .Include(a => a.Batch)
                            .Include(a => a.Stock)
                            .Where(a => a.RequestItemId == item.Id && a.Status == "ACTIVE")
                            .OrderBy(a => a.Batch.ExpiryDate ?? DateTime.MaxValue)
                            .ThenBy(a => a.Batch.CreatedAt)
                            .ToListAsync();

                        // Block if any allocated batch has expired or quarantined
                        var expiredAlloc = activeAllocs.FirstOrDefault(a =>
                            a.Batch.Status == "EXPIRED" ||
                            a.Batch.Status == "QUARANTINE" ||
                            (a.Batch.ExpiryDate != null && a.Batch.ExpiryDate <= now));

                        if (expiredAlloc != null)
                        {
                            // Release all allocations, revert request to PENDING_APPROVAL, notify manager
                            await _reservationService.ReleaseAllocationsForRequestAsync(lockedRequest.Id, $"Allocated batch '{expiredAlloc.Batch.BatchNo}' expired or quarantined before gate confirmation.");
                            lockedRequest.Status = RequestStatus.PendingApproval;
                            lockedRequest.UpdatedAt = now;
                            lockedRequest.RowVersion++;

                            _db.RequestStatusHistories.Add(new RequestStatusHistory
                            {
                                Id = Guid.NewGuid(),
                                RequestId = lockedRequest.Id,
                                FromStatus = RequestStatus.ReadyForGate,
                                ToStatus = RequestStatus.PendingApproval,
                                ChangedBy = gateOperatorId,
                                Comment = $"Gate OUT blocked: allocated batch '{expiredAlloc.Batch.BatchNo}' has expired. Reverted to PENDING_APPROVAL for manager re-approval.",
                                ChangedAt = now
                            });

                            _db.AuditLogs.Add(new AuditLog
                            {
                                Id = Guid.NewGuid(),
                                UserId = gateOperatorId,
                                Action = "GATE_OUT_BLOCKED_BATCH_EXPIRED",
                                EntityName = "MaterialRequest",
                                EntityId = lockedRequest.Id,
                                NewValues = System.Text.Json.JsonSerializer.Serialize(new
                                {
                                    message = $"Gate OUT blocked: allocated batch '{expiredAlloc.Batch.BatchNo}' expired or quarantined. Reverted to PENDING_APPROVAL and reservations released.",
                                    batchNo = expiredAlloc.Batch.BatchNo,
                                    batchId = expiredAlloc.BatchId,
                                    status = expiredAlloc.Batch.Status,
                                    expiryDate = expiredAlloc.Batch.ExpiryDate
                                }),
                                CreatedAt = now
                            });

                            var managers = await _db.Users
                                .Include(u => u.Roles)
                                .Where(u => u.IsActive && u.Roles.Any(r => r.Name == "MANAGER"))
                                .ToListAsync();

                            foreach (var mgr in managers)
                            {
                                _db.Notifications.Add(new Notification
                                {
                                    Id = Guid.NewGuid(),
                                    UserId = mgr.Id,
                                    Title = "Gate OUT Blocked - Batch Expired",
                                    Message = $"Request {lockedRequest.RequestNo} was blocked at gate because allocated batch '{expiredAlloc.Batch.BatchNo}' expired. Request reverted to PENDING_APPROVAL.",
                                    NotificationType = "GATE_BLOCKED_BATCH_EXPIRED",
                                    IsRead = false,
                                    CreatedAt = now
                                });
                            }

                            await _db.SaveChangesAsync();
                            await tx.CommitAsync(); // Commit so DB state (PendingApproval, RELEASED allocs) persists before exception surfaces

                            throw new InvalidOperationException($"GATE_OUT_BLOCKED: Allocated batch '{expiredAlloc.Batch.BatchNo}' for material '{item.Material?.Name}' has expired. Request reverted to PENDING_APPROVAL for re-allocation.");
                        }

                        if (activeAllocs.Count > 0)
                        {
                            decimal remainingToDeduct = confirmedQty;

                            foreach (var alloc in activeAllocs)
                            {
                                if (remainingToDeduct <= 0)
                                {
                                    // Release excess allocation
                                    alloc.Status = "RELEASED";
                                    alloc.ReleasedAt = now;
                                    alloc.ReleaseReason = "Partial OUT confirmation — excess allocation released";
                                    if (alloc.Stock != null)
                                    {
                                        alloc.Stock.ReservedQuantity = Math.Max(0m, alloc.Stock.ReservedQuantity - alloc.Quantity);
                                        alloc.Stock.UpdatedAt = now;
                                    }
                                    continue;
                                }

                                decimal deductFromThisAlloc = Math.Min(alloc.Quantity, remainingToDeduct);
                                var stock = alloc.Stock ?? await _db.InventoryStocks.FirstOrDefaultAsync(s => s.Id == alloc.StockId);
                                if (stock == null) continue;

                                await _db.Entry(stock).ReloadAsync();

                                decimal batchStockBefore = stock.Quantity;
                                stock.Quantity -= deductFromThisAlloc;
                                stock.ReservedQuantity = Math.Max(0m, stock.ReservedQuantity - alloc.Quantity);
                                stock.UpdatedAt = now;
                                decimal batchStockAfter = stock.Quantity;
                                remainingToDeduct -= deductFromThisAlloc;

                                if (stock.Quantity == 0)
                                {
                                    alloc.Batch.Status = "DEPLETED";
                                    alloc.Batch.UpdatedAt = now;
                                }

                                alloc.Status = "CONSUMED";
                                alloc.ReleasedAt = now;
                                if (deductFromThisAlloc < alloc.Quantity)
                                {
                                    alloc.ReleaseReason = $"Partial consumption: {deductFromThisAlloc} consumed, remainder released";
                                }

                                var outTx = new InventoryTransaction
                                {
                                    Id = Guid.NewGuid(),
                                    MaterialId = item.MaterialId,
                                    BatchId = alloc.BatchId,
                                    LocationId = alloc.LocationId,
                                    RequestId = lockedRequest.Id,
                                    TransactionType = lockedRequest.RequestType,
                                    Quantity = deductFromThisAlloc,
                                    QuantityBefore = batchStockBefore,
                                    QuantityAfter = batchStockAfter,
                                    PerformedBy = gateOperatorId,
                                    CreatedAt = now
                                };
                                _db.InventoryTransactions.Add(outTx);
                            }

                            if (remainingToDeduct > 0)
                            {
                                throw new InvalidOperationException($"INSUFFICIENT_ALLOCATION: Confirmed quantity ({confirmedQty:F3}) exceeds total active allocations ({activeAllocs.Sum(a => a.Quantity):F3}) for item '{item.Material?.Name}'.");
                            }
                        }
                        else
                        {
                            // Backwards compatible fallback if request had no pre-allocations (legacy tests)
                            var candidateStocks = await _db.InventoryStocks
                                .Include(s => s.Batch)
                                .Where(s => s.MaterialId == item.MaterialId && s.Quantity > 0 &&
                                            (s.Batch.Status == "AVAILABLE" || s.Batch.Status == "LEGACY"))
                                .OrderBy(s => s.Batch.ExpiryDate ?? DateTime.MaxValue)
                                .ThenBy(s => s.Batch.CreatedAt)
                                .ThenBy(s => s.Id)
                                .ToListAsync();

                            decimal remainingToDeduct = confirmedQty;

                            foreach (var cand in candidateStocks)
                            {
                                if (remainingToDeduct <= 0) break;

                                await _db.Entry(cand).ReloadAsync();
                                decimal deductFromThisBatch = Math.Min(cand.Quantity, remainingToDeduct);
                                decimal batchStockBefore = cand.Quantity;
                                cand.Quantity -= deductFromThisBatch;
                                cand.ReservedQuantity = Math.Max(0m, Math.Min(cand.ReservedQuantity, cand.Quantity));
                                cand.UpdatedAt = now;
                                decimal batchStockAfter = cand.Quantity;
                                remainingToDeduct -= deductFromThisBatch;

                                if (cand.Quantity == 0)
                                {
                                    cand.Batch.Status = "DEPLETED";
                                    cand.Batch.UpdatedAt = now;
                                }

                                var outTx = new InventoryTransaction
                                {
                                    Id = Guid.NewGuid(),
                                    MaterialId = item.MaterialId,
                                    BatchId = cand.BatchId,
                                    LocationId = cand.LocationId,
                                    RequestId = lockedRequest.Id,
                                    TransactionType = lockedRequest.RequestType,
                                    Quantity = deductFromThisBatch,
                                    QuantityBefore = batchStockBefore,
                                    QuantityAfter = batchStockAfter,
                                    PerformedBy = gateOperatorId,
                                    CreatedAt = now
                                };
                                _db.InventoryTransactions.Add(outTx);
                            }

                            if (remainingToDeduct > 0)
                            {
                                throw new InvalidOperationException($"INSUFFICIENT_STOCK: Could not deduct {remainingToDeduct:F3} of '{item.Material?.Name}' from available non-expired batches.");
                            }
                        }
                    }

                    if (lockedRequest.RequestType == RequestType.Out && item.Material != null && stockAfter < item.Material.MinimumStock)
                    {
                        lowStockMaterials.Add((item.Material, stockAfter));
                    }

                    stockChanges.Add(new ConfirmedItemStockResultDto
                    {
                        MaterialId = item.MaterialId,
                        MaterialCode = item.Material?.MaterialCode ?? "",
                        MaterialName = item.Material?.Name ?? "",
                        UnitAbbreviation = item.Material?.Unit?.Abbreviation ?? "",
                        ConfirmedQuantity = confirmedQty,
                        StockBefore = stockBefore,
                        StockAfter = stockAfter
                    });
                }
                else
                {
                    stockChanges.Add(new ConfirmedItemStockResultDto
                    {
                        MaterialId = item.MaterialId,
                        MaterialCode = item.Material?.MaterialCode ?? "",
                        MaterialName = item.Material?.Name ?? "",
                        UnitAbbreviation = item.Material?.Unit?.Abbreviation ?? "",
                        ConfirmedQuantity = 0m,
                        StockBefore = 0m,
                        StockAfter = 0m
                    });
                }
            }

            // Insert gate_transactions
            var gateTx = new GateTransaction
            {
                Id = Guid.NewGuid(),
                RequestId = lockedRequest.Id,
                GateOperatorId = gateOperatorId,
                GateAction = lockedRequest.RequestType,
                ScanMethod = dto.ScanMethod.Trim().ToUpperInvariant(),
                VehicleNumber = !string.IsNullOrWhiteSpace(dto.VehicleNumber) ? dto.VehicleNumber.Trim() : lockedRequest.Vehicle?.VehicleNumber,
                DriverName = !string.IsNullOrWhiteSpace(dto.DriverName) ? dto.DriverName.Trim() : lockedRequest.Driver?.Name,
                ConfirmedAt = now,
                Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim()
            };
            _db.GateTransactions.Add(gateTx);

            // 5. READY_FOR_GATE -> COMPLETED through state machine
            await TransitionInternalAsync(lockedRequest, RequestStatus.Completed, gateOperatorId, $"Gate confirmed via {gateTx.ScanMethod}");
            lockedRequest.CompletedAt = now;

            // Deactivate QR code
            var qr = await _db.QrCodes.FirstOrDefaultAsync(q => q.RequestId == lockedRequest.Id);
            if (qr != null)
            {
                qr.IsActive = false;
            }

            // 6. Notifications
            // Requester
            _db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = lockedRequest.RequestedBy,
                Title = $"Request {lockedRequest.RequestNo} Confirmed at Gate",
                Message = $"Your {lockedRequest.RequestType} request {lockedRequest.RequestNo} has been confirmed at the gate and completed.",
                NotificationType = "GATE_CONFIRMED",
                IsRead = false,
                CreatedAt = now
            });

            // Low stock notifications to Managers and Admins
            if (lowStockMaterials.Count > 0)
            {
                var managersAndAdmins = await _db.Users
                    .Include(u => u.Roles)
                    .Where(u => u.IsActive && u.Roles.Any(r => r.Name == "MANAGER" || r.Name == "ADMIN"))
                    .ToListAsync();

                var distinctLowStock = lowStockMaterials
                    .GroupBy(m => m.Material.Id)
                    .Select(g => g.First())
                    .ToList();

                foreach (var (mat, newStock) in distinctLowStock)
                {
                    foreach (var recipient in managersAndAdmins)
                    {
                        _db.Notifications.Add(new Notification
                        {
                            Id = Guid.NewGuid(),
                            UserId = recipient.Id,
                            Title = $"Low Stock Alert: {mat.Name}",
                            Message = $"Low stock alert for {mat.Name} ({mat.MaterialCode}): Current stock is {newStock:F3}, which is below the minimum threshold of {mat.MinimumStock:F3}.",
                            NotificationType = "LOW_STOCK_ALERT",
                            IsRead = false,
                            CreatedAt = now
                        });
                    }
                }
            }

            // Audit log
            await _audit.LogAsync(
                "GATE_CONFIRM",
                "MaterialRequest",
                lockedRequest.Id,
                null,
                new
                {
                    lockedRequest.RequestNo,
                    lockedRequest.RequestType,
                    gateTx.ScanMethod,
                    gateTx.VehicleNumber,
                    gateTx.DriverName,
                    StockChanges = stockChanges
                },
                gateOperatorId,
                ipAddress);

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            var operatorUser = await _db.Users.FindAsync(gateOperatorId);

            return new ConfirmGateResultDto
            {
                RequestId = lockedRequest.Id,
                RequestNo = lockedRequest.RequestNo,
                RequestType = lockedRequest.RequestType,
                Status = RequestStatus.Completed,
                ConfirmedAt = now,
                OperatorName = operatorUser?.FullName ?? "Gate Operator",
                ScanMethod = gateTx.ScanMethod,
                ItemStockChanges = stockChanges
            };
        }
        catch
        {
            // Guard against rollback on an already-committed transaction (e.g. GATE_OUT_BLOCKED or GateVariance paths
            // commit early before throwing). Silently ignore rollback failures in those cases.
            try { await tx.RollbackAsync(); } catch { /* already committed — no-op */ }
            throw;
        }
    }

    public async Task<PagedResult<GateReadyItemDto>> GetReadyQueueAsync(GateReadyFilterParams filter)
    {
        var query = _db.MaterialRequests
            .AsNoTracking()
            .Include(r => r.RequestedByNavigation)
            .Include(r => r.Supplier)
            .Include(r => r.Vehicle)
            .Include(r => r.Driver)
            .Include(r => r.RequestItems)
            .Include(r => r.ApprovalHistories)
            .Where(r => r.Status == RequestStatus.ReadyForGate);

        if (!string.IsNullOrWhiteSpace(filter.RequestType))
        {
            var reqType = filter.RequestType.Trim().ToUpperInvariant();
            query = query.Where(r => r.RequestType == reqType);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim().ToLower();
            query = query.Where(r =>
                r.RequestNo.ToLower().Contains(s) ||
                r.RequestedByNavigation.FullName.ToLower().Contains(s) ||
                (r.Supplier != null && r.Supplier.Name.ToLower().Contains(s)) ||
                (r.Destination != null && r.Destination.ToLower().Contains(s)) ||
                (r.Vehicle != null && r.Vehicle.VehicleNumber.ToLower().Contains(s)) ||
                (r.Driver != null && r.Driver.Name.ToLower().Contains(s)));
        }

        var totalCount = await query.CountAsync();

        // Oldest approved first (ApprovalHistories.CreatedAt ASC, then UpdatedAt ASC)
        var items = await query
            .OrderBy(r => r.ApprovalHistories.OrderByDescending(a => a.CreatedAt).Select(a => a.CreatedAt).FirstOrDefault())
            .ThenBy(r => r.UpdatedAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(r => new GateReadyItemDto
            {
                RequestId = r.Id,
                RequestNo = r.RequestNo,
                RequestType = r.RequestType,
                Status = r.Status,
                RequesterName = r.RequestedByNavigation.FullName,
                SupplierOrDestination = r.RequestType == RequestType.In ? (r.Supplier != null ? r.Supplier.Name : null) : r.Destination,
                VehicleNumber = r.Vehicle != null ? r.Vehicle.VehicleNumber : null,
                DriverName = r.Driver != null ? r.Driver.Name : null,
                ItemCount = r.RequestItems.Count,
                TotalQuantity = r.RequestItems.Sum(i => i.ActualQuantity ?? i.RequestedQuantity),
                ApprovedAt = r.ApprovalHistories.OrderByDescending(a => a.CreatedAt).Select(a => a.CreatedAt).FirstOrDefault(),
                RowVersion = r.RowVersion
            })
            .ToListAsync();

        return new PagedResult<GateReadyItemDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = filter.Page,
            PageSize = filter.PageSize
        };
    }

    public async Task<PagedResult<GateHistoryItemDto>> GetGateHistoryAsync(Guid gateOperatorId, bool isAdmin, GateHistoryFilterParams filter)
    {
        var query = _db.GateTransactions
            .AsNoTracking()
            .Include(g => g.GateOperator)
            .Include(g => g.Request)
                .ThenInclude(r => r.RequestItems)
            .AsQueryable();

        if (!isAdmin)
        {
            query = query.Where(g => g.GateOperatorId == gateOperatorId);
        }

        if (!string.IsNullOrWhiteSpace(filter.RequestType))
        {
            var reqType = filter.RequestType.Trim().ToUpperInvariant();
            query = query.Where(g => g.GateAction == reqType);
        }

        if (filter.DateFrom.HasValue)
        {
            query = query.Where(g => g.ConfirmedAt >= filter.DateFrom.Value);
        }

        if (filter.DateTo.HasValue)
        {
            query = query.Where(g => g.ConfirmedAt <= filter.DateTo.Value);
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderByDescending(g => g.ConfirmedAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(g => new GateHistoryItemDto
            {
                GateTransactionId = g.Id,
                RequestId = g.RequestId,
                RequestNo = g.Request.RequestNo,
                RequestType = g.GateAction,
                ScanMethod = g.ScanMethod ?? "MANUAL",
                GateOperatorName = g.GateOperator.FullName,
                VehicleNumber = g.VehicleNumber,
                DriverName = g.DriverName,
                ConfirmedAt = g.ConfirmedAt,
                Remarks = g.Remarks,
                ItemCount = g.Request.RequestItems.Count,
                TotalConfirmedQuantity = g.Request.RequestItems.Sum(i => i.ConfirmedQuantity ?? 0m)
            })
            .ToListAsync();

        return new PagedResult<GateHistoryItemDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = filter.Page,
            PageSize = filter.PageSize
        };
    }

    public async Task<GateSummaryDto> GetSummaryAsync()
    {
        var readyNowCount = await _db.MaterialRequests
            .CountAsync(r => r.Status == RequestStatus.ReadyForGate);

        var today = DateTime.UtcNow.Date;

        var completedTodayIn = await _db.GateTransactions
            .CountAsync(g => g.GateAction == RequestType.In && g.ConfirmedAt >= today);

        var completedTodayOut = await _db.GateTransactions
            .CountAsync(g => g.GateAction == RequestType.Out && g.ConfirmedAt >= today);

        // Average time-to-gate: duration from when request reached READY_FOR_GATE (approval time) to confirmedAt
        var completedTodayRequests = await _db.MaterialRequests
            .AsNoTracking()
            .Include(r => r.ApprovalHistories)
            .Include(r => r.GateTransaction)
            .Where(r => r.Status == RequestStatus.Completed && r.CompletedAt >= today && r.GateTransaction != null)
            .ToListAsync();

        double avgMinutes = 0;
        if (completedTodayRequests.Count > 0)
        {
            var durations = new List<double>();
            foreach (var r in completedTodayRequests)
            {
                var approvedAt = r.ApprovalHistories?
                    .Where(a => a.Action == "APPROVED")
                    .OrderByDescending(a => a.CreatedAt)
                    .Select(a => a.CreatedAt)
                    .FirstOrDefault();

                if (approvedAt.HasValue && approvedAt.Value != default && r.CompletedAt.HasValue)
                {
                    durations.Add(Math.Max(0, (r.CompletedAt.Value - approvedAt.Value).TotalMinutes));
                }
            }

            if (durations.Count > 0)
            {
                avgMinutes = Math.Round(durations.Average(), 1);
            }
        }

        return new GateSummaryDto
        {
            ReadyNowCount = readyNowCount,
            CompletedTodayInCount = completedTodayIn,
            CompletedTodayOutCount = completedTodayOut,
            AverageTimeToGateMinutes = avgMinutes
        };
    }

    public async Task<byte[]> GetRequestQrImageAsync(Guid requestId, Guid currentUserId, string userRole)
    {
        var request = await _db.MaterialRequests
            .Include(r => r.QrCode)
            .FirstOrDefaultAsync(r => r.Id == requestId)
            ?? throw new KeyNotFoundException("Request not found.");

        if (request.Status == RequestStatus.Draft)
            throw new KeyNotFoundException("QR code is not available for draft requests.");

        var roleUpper = userRole.ToUpperInvariant();
        bool isGateOperatorAllowed = roleUpper == "GATE_OPERATOR" && 
            (request.Status == RequestStatus.ReadyForGate || request.Status == RequestStatus.Completed);

        bool hasAccess = roleUpper == "ADMIN" ||
                         roleUpper == "MANAGER" ||
                         isGateOperatorAllowed ||
                         request.RequestedBy == currentUserId;

        if (!hasAccess)
            throw new KeyNotFoundException("Request not found.");

        var qrValue = request.QrCode?.QrValue ?? request.RequestNo;
        return _qrCodeService.GenerateQrCodePng(qrValue);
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
}
