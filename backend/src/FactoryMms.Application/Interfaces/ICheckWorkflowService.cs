using System;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Checks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Requests;

namespace FactoryMms.Application.Interfaces;

public interface ICheckWorkflowService
{
    Task<PagedResult<PendingCheckDto>> GetPendingChecksAsync(PendingCheckFilterParams filter);
    Task<CheckDetailDto> GetCheckDetailAsync(Guid requestId, Guid currentUserId, bool isAdmin);
    Task<MaterialRequestDto> SubmitInspectionAsync(Guid requestId, SubmitInspectionDto dto, Guid currentUserId, string? ipAddress);
    Task<PagedResult<InspectionHistoryDto>> GetInspectionHistoryAsync(Guid currentUserId, InspectionHistoryFilterParams filter);
    Task<CheckSummaryDto> GetCheckSummaryAsync(Guid currentUserId);
}
