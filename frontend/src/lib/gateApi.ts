import { api } from './api';
import { ApiResponse } from '@/types/auth';
import { PagedResult } from '@/types/masterData';
import {
  GateSummary,
  GateReadyItem,
  GateReadyFilterParams,
  GateLookupResponse,
  ConfirmGateDto,
  ConfirmGateResult,
  GateHistoryItem,
  GateHistoryFilterParams,
} from '@/types/gate';

const toQS = (params?: Record<string, unknown>) => {
  if (!params) return '';
  const sp = new URLSearchParams();
  Object.entries(params).forEach(([k, v]) => {
    if (v !== undefined && v !== null && v !== '') sp.append(k, String(v));
  });
  const s = sp.toString();
  return s ? `?${s}` : '';
};

export const gateApi = {
  getSummary: async (): Promise<GateSummary> => {
    const res = await api.get<ApiResponse<GateSummary>>('/v1/gate/summary');
    return res.data.data!;
  },

  getReadyQueue: async (filters?: GateReadyFilterParams): Promise<PagedResult<GateReadyItem>> => {
    const res = await api.get<ApiResponse<PagedResult<GateReadyItem>>>(
      `/v1/gate/ready${toQS(filters as Record<string, unknown>)}`
    );
    return res.data.data!;
  },

  lookupByRequestNo: async (requestNo: string): Promise<GateLookupResponse> => {
    const normalized = encodeURIComponent((requestNo || '').trim());
    const res = await api.get<ApiResponse<GateLookupResponse>>(`/v1/gate/lookup/${normalized}`);
    return res.data.data!;
  },

  confirmPassage: async (dto: ConfirmGateDto): Promise<ConfirmGateResult> => {
    const res = await api.post<ApiResponse<ConfirmGateResult>>('/v1/gate/confirm', dto);
    return res.data.data!;
  },

  getHistory: async (filters?: GateHistoryFilterParams): Promise<PagedResult<GateHistoryItem>> => {
    const res = await api.get<ApiResponse<PagedResult<GateHistoryItem>>>(
      `/v1/gate/history${toQS(filters as Record<string, unknown>)}`
    );
    return res.data.data!;
  },

  getQrBlobUrl: async (requestId: string): Promise<string> => {
    const res = await api.get(`/v1/requests/${requestId}/qr`, {
      responseType: 'blob',
    });
    return URL.createObjectURL(res.data);
  },
};
