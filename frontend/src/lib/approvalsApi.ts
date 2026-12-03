import { api } from './api';
import { ApiResponse } from '@/types/auth';
import { PagedResult } from '@/types/masterData';
import { MaterialRequest } from '@/types/requests';
import {
  PendingApproval,
  ApprovalDetail,
  SubmitApprovalPayload,
  ApprovalHistoryItem,
  ApprovalSummary,
  PendingApprovalFilterParams,
  ApprovalHistoryFilterParams,
} from '@/types/approvals';

const toQueryString = (params?: Record<string, unknown>) => {
  if (!params) return '';
  const searchParams = new URLSearchParams();
  Object.entries(params).forEach(([key, value]) => {
    if (value !== undefined && value !== null && value !== '') {
      searchParams.append(key, String(value));
    }
  });
  const qs = searchParams.toString();
  return qs ? `?${qs}` : '';
};

export const approvalsApi = {
  // GET /api/v1/approvals/pending
  getPending: async (params?: PendingApprovalFilterParams): Promise<PagedResult<PendingApproval>> => {
    const res = await api.get<ApiResponse<PagedResult<PendingApproval>>>(
      `/v1/approvals/pending${toQueryString(params as Record<string, unknown>)}`
    );
    return res.data.data!;
  },

  // GET /api/v1/approvals/{id}
  getDetail: async (requestId: string): Promise<ApprovalDetail> => {
    const res = await api.get<ApiResponse<ApprovalDetail>>(`/v1/approvals/${requestId}`);
    return res.data.data!;
  },

  // POST /api/v1/approvals/{id}/decide
  submitDecision: async (requestId: string, payload: SubmitApprovalPayload): Promise<MaterialRequest> => {
    const res = await api.post<ApiResponse<MaterialRequest>>(`/v1/approvals/${requestId}/decide`, payload);
    return res.data.data!;
  },

  // GET /api/v1/approvals/history
  getHistory: async (params?: ApprovalHistoryFilterParams): Promise<PagedResult<ApprovalHistoryItem>> => {
    const res = await api.get<ApiResponse<PagedResult<ApprovalHistoryItem>>>(
      `/v1/approvals/history${toQueryString(params as Record<string, unknown>)}`
    );
    return res.data.data!;
  },

  // GET /api/v1/approvals/summary
  getSummary: async (): Promise<ApprovalSummary> => {
    const res = await api.get<ApiResponse<ApprovalSummary>>('/v1/approvals/summary');
    return res.data.data!;
  },
};
