import { api } from './api';
import { ApiResponse } from '@/types/auth';
import { PagedResult } from '@/types/masterData';
import { MaterialRequest } from '@/types/requests';
import {
  PendingCheck,
  CheckDetail,
  SubmitInspectionPayload,
  InspectionHistory,
  CheckSummary,
  PendingCheckFilterParams,
  InspectionHistoryFilterParams,
} from '@/types/checks';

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

export const checksApi = {
  // GET /api/v1/checks/pending
  getPending: async (params?: PendingCheckFilterParams): Promise<PagedResult<PendingCheck>> => {
    const res = await api.get<ApiResponse<PagedResult<PendingCheck>>>(
      `/v1/checks/pending${toQueryString(params as Record<string, unknown>)}`
    );
    return res.data.data!;
  },

  // GET /api/v1/checks/{id}
  getDetail: async (requestId: string): Promise<CheckDetail> => {
    const res = await api.get<ApiResponse<CheckDetail>>(`/v1/checks/${requestId}`);
    return res.data.data!;
  },

  // POST /api/v1/checks/{id}
  submitInspection: async (requestId: string, payload: SubmitInspectionPayload): Promise<MaterialRequest> => {
    const res = await api.post<ApiResponse<MaterialRequest>>(`/v1/checks/${requestId}`, payload);
    return res.data.data!;
  },

  // GET /api/v1/checks/history
  getHistory: async (params?: InspectionHistoryFilterParams): Promise<PagedResult<InspectionHistory>> => {
    const res = await api.get<ApiResponse<PagedResult<InspectionHistory>>>(
      `/v1/checks/history${toQueryString(params as Record<string, unknown>)}`
    );
    return res.data.data!;
  },

  // GET /api/v1/checks/summary
  getSummary: async (): Promise<CheckSummary> => {
    const res = await api.get<ApiResponse<CheckSummary>>('/v1/checks/summary');
    return res.data.data!;
  },
};
