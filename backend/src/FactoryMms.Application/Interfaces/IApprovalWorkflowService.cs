using System;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Approvals;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Requests;

namespace FactoryMms.Application.Interfaces;

public interface IApprovalWorkflowService
{
    Task<PagedResult<PendingApprovalDto>> GetPendingApprovalsAsync(PendingApprovalFilterParams filter);
    Task<ApprovalDetailDto> GetApprovalDetailAsync(Guid requestId, Guid currentUserId, bool isAdmin);
    Task<MaterialRequestDto> SubmitApprovalAsync(Guid requestId, SubmitApprovalDto dto, Guid currentUserId, string? ipAddress);
    Task<PagedResult<ApprovalHistoryItemDto>> GetApprovalHistoryAsync(Guid currentUserId, bool isAdmin, ApprovalHistoryFilterParams filter);
    Task<ApprovalSummaryDto> GetApprovalSummaryAsync(Guid currentUserId);
}
