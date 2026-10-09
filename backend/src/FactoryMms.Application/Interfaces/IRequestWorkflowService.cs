using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Common;
using FactoryMms.Application.DTOs.Requests;

namespace FactoryMms.Application.Interfaces;

public interface IRequestWorkflowService
{
    Task<MaterialRequestDto> CreateDraftAsync(Guid userId, CreateRequestDto dto);
    Task<MaterialRequestDto> UpdateDraftAsync(Guid userId, Guid requestId, UpdateRequestDto dto);
    Task<MaterialRequestDto> SubmitAsync(Guid userId, Guid requestId);
    Task<MaterialRequestDto> CancelAsync(Guid userId, Guid requestId, CancelRequestDto dto);
    Task<MaterialRequestDto> ResubmitAsync(Guid userId, Guid requestId, ResubmitRequestDto dto);
    Task<MaterialRequestDto> GetByIdAsync(Guid userId, string userRole, Guid requestId);
    Task<PagedResult<MaterialRequestDto>> GetListAsync(Guid userId, string userRole, RequestFilterParams filters);
    Task<RequestSummaryDto> GetSummaryAsync(Guid userId, string userRole);
}

public interface INotificationService
{
    Task<PagedResult<NotificationDto>> GetMyNotificationsAsync(Guid userId, bool? unreadOnly, int page, int pageSize);
    Task<int> GetUnreadCountAsync(Guid userId);
    Task MarkAsReadAsync(Guid userId, Guid notificationId);
    Task MarkAllAsReadAsync(Guid userId);
}
