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
    private readonly IConfiguration _configuration;
    private readonly ILogger<GateWorkflowService> _logger;

    private static readonly Dictionary<string, HashSet<string>> AllowedTransitions = new()
    {
        [RequestStatus.ReadyForGate] = new() { RequestStatus.Completed, RequestStatus.Cancelled }
    };

    public GateWorkflowService(
        AppDbContext db,
        IAuditLogService audit,
        IQrCodeService qrCodeService,
        IConfiguration configuration,
        ILogger<GateWorkflowService> logger)
    {
        _db = db;
        _audit = audit;
        _qrCodeService = qrCodeService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<GateLookupResponseDto> LookupByRequestNoAsync(string requestNo)
    {
        var normalizedNo = (requestNo ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedNo))
            throw new KeyNotFoundException("Request number not found.");

        var request = await _db.MaterialRequests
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
                    .ThenInclude(m => m.InventoryStock)
            .FirstOrDefaultAsync(r => r.RequestNo.ToUpper() == normalizedNo);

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
            var currentStock = i.Material?.InventoryStock?.Quantity ?? 0m;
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
                StockSufficient = isSufficient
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
                .Include(r => r.RequestItems)
                    .ThenInclude(i => i.Material)
                .FirstOrDefaultAsync(r => r.Id == initialRequest.Id)
                ?? throw new KeyNotFoundException("Request not found during locking.");

            // Re-verify status and rowVersion under lock
            if (lockedRequest.Status != RequestStatus.ReadyForGate)
                throw new InvalidOperationException($"INVALID_TRANSITION: Request is in status '{lockedRequest.Status}', expected '{RequestStatus.ReadyForGate}'.");

            if (lockedRequest.RowVersion != dto.RowVersion)
                throw new InvalidOperationException("The request was modified by another transaction. RowVersion mismatch.");

            if (lockedRequest.RequestedBy == gateOperatorId)
                throw new UnauthorizedAccessException("Segregation of duties: A gate operator cannot confirm a request they created.");

            // 2. Lock inventory_stock rows in consistent material_id order to avoid deadlocks
            var orderedMaterialIds = lockedRequest.RequestItems
                .Select(i => i.MaterialId)
                .Distinct()
                .OrderBy(id => id)
                .ToList();

            foreach (var matId in orderedMaterialIds)
            {
                var stockExists = await _db.InventoryStocks.AnyAsync(s => s.MaterialId == matId);
                if (!stockExists)
                {
                    _db.InventoryStocks.Add(new InventoryStock
                    {
                        Id = Guid.NewGuid(),
                        MaterialId = matId,
                        Quantity = 0m,
                        UpdatedAt = DateTime.UtcNow
                    });
                    await _db.SaveChangesAsync();
                }

                await _db.Database.ExecuteSqlRawAsync(
                    "SELECT id FROM public.inventory_stock WHERE material_id = {0} FOR UPDATE;", matId);
            }

            var stockRows = await _db.InventoryStocks
                .Where(s => orderedMaterialIds.Contains(s.MaterialId))
                .ToDictionaryAsync(s => s.MaterialId);

            var itemDtoMap = dto.Items.ToDictionary(i => i.RequestItemId, i => i.ConfirmedQuantity);

            // 3. OUT hard stock check inside the transaction
            if (lockedRequest.RequestType == RequestType.Out)
            {
                var shortages = new List<string>();
                foreach (var item in lockedRequest.RequestItems)
                {
                    var confirmedQty = itemDtoMap[item.Id];
                    if (confirmedQty > 0)
                    {
                        var available = stockRows.TryGetValue(item.MaterialId, out var s) ? s.Quantity : 0m;
                        if (confirmedQty > available)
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

            // 4. Update items, write gate_transactions, write inventory_transactions, update inventory_stock
            var now = DateTime.UtcNow;
            var stockChanges = new List<ConfirmedItemStockResultDto>();
            var lowStockMaterials = new List<(Material Material, decimal NewStock)>();

            foreach (var item in lockedRequest.RequestItems)
            {
                var confirmedQty = itemDtoMap[item.Id];
                item.ConfirmedQuantity = confirmedQty;

                var stock = stockRows[item.MaterialId];
                var stockBefore = stock.Quantity;
                decimal stockAfter = stockBefore;

                if (confirmedQty > 0)
                {
                    if (lockedRequest.RequestType == RequestType.In)
                    {
                        stockAfter = stockBefore + confirmedQty;
                    }
                    else // OUT
                    {
                        stockAfter = stockBefore - confirmedQty;
                    }

                    stock.Quantity = stockAfter;
                    stock.UpdatedAt = now;

                    // Positive quantity always, direction from transaction_type
                    var invTx = new InventoryTransaction
                    {
                        Id = Guid.NewGuid(),
                        MaterialId = item.MaterialId,
                        RequestId = lockedRequest.Id,
                        TransactionType = lockedRequest.RequestType,
                        Quantity = confirmedQty,
                        QuantityBefore = stockBefore,
                        QuantityAfter = stockAfter,
                        PerformedBy = gateOperatorId,
                        CreatedAt = now
                    };
                    _db.InventoryTransactions.Add(invTx);

                    if (lockedRequest.RequestType == RequestType.Out && item.Material != null && stockAfter < item.Material.MinimumStock)
                    {
                        lowStockMaterials.Add((item.Material, stockAfter));
                    }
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
            await tx.RollbackAsync();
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
