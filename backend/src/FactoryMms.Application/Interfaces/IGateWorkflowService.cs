using System;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Gate;

namespace FactoryMms.Application.Interfaces;

public interface IGateWorkflowService
{
    Task<GateLookupResponseDto> LookupByRequestNoAsync(string requestNo);
    Task<ConfirmGateResultDto> ConfirmAsync(ConfirmGateDto dto, Guid gateOperatorId, string? ipAddress);
    Task<PagedResult<GateReadyItemDto>> GetReadyQueueAsync(GateReadyFilterParams filter);
    Task<PagedResult<GateHistoryItemDto>> GetGateHistoryAsync(Guid gateOperatorId, bool isAdmin, GateHistoryFilterParams filter);
    Task<GateSummaryDto> GetSummaryAsync();
    Task<byte[]> GetRequestQrImageAsync(Guid requestId, Guid currentUserId, string userRole);
}
