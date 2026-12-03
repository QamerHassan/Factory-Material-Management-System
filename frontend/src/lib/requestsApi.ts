import { api } from './api';
import {
  MaterialRequest,
  CreateRequestPayload,
  UpdateRequestPayload,
  RequestFilterParams,
  RequestSummary,
  Notification,
} from '@/types/requests';
import { ApiResponse } from '@/types/auth';
import { PagedResult } from '@/types/masterData';

const toQS = (params?: Record<string, unknown>) => {
  if (!params) return '';
  const sp = new URLSearchParams();
  Object.entries(params).forEach(([k, v]) => {
    if (v !== undefined && v !== null && v !== '') sp.append(k, String(v));
  });
  const s = sp.toString();
  return s ? `?${s}` : '';
};

export const requestsApi = {
  // ── Requests ──────────────────────────────────────────────────────────────
  create: async (data: CreateRequestPayload) => {
    const res = await api.post<ApiResponse<MaterialRequest>>('/v1/requests', data);
    return res.data.data!;
  },

  update: async (id: string, data: UpdateRequestPayload) => {
    const res = await api.put<ApiResponse<MaterialRequest>>(`/v1/requests/${id}`, data);
    return res.data.data!;
  },

  submit: async (id: string) => {
    const res = await api.post<ApiResponse<MaterialRequest>>(`/v1/requests/${id}/submit`);
    return res.data.data!;
  },

  cancel: async (id: string, reason: string) => {
    const res = await api.post<ApiResponse<MaterialRequest>>(`/v1/requests/${id}/cancel`, { reason });
    return res.data.data!;
  },

  getById: async (id: string) => {
    const res = await api.get<ApiResponse<MaterialRequest>>(`/v1/requests/${id}`);
    return res.data.data!;
  },

  getList: async (filters?: RequestFilterParams) => {
    const res = await api.get<ApiResponse<PagedResult<MaterialRequest>>>(
      `/v1/requests${toQS(filters as Record<string, unknown>)}`
    );
    return res.data.data!;
  },

  getSummary: async () => {
    const res = await api.get<ApiResponse<RequestSummary>>('/v1/requests/summary');
    return res.data.data!;
  },

  // ── Notifications ─────────────────────────────────────────────────────────
  getNotifications: async (params?: { unread?: boolean; page?: number; pageSize?: number }) => {
    const res = await api.get<ApiResponse<PagedResult<Notification>>>(
      `/v1/notifications${toQS(params as Record<string, unknown>)}`
    );
    return res.data.data!;
  },

  getUnreadCount: async () => {
    const res = await api.get<ApiResponse<number>>('/v1/notifications/unread-count');
    return res.data.data ?? 0;
  },

  markNotificationRead: async (id: string) => {
    await api.post(`/v1/notifications/${id}/read`);
  },

  markAllNotificationsRead: async () => {
    await api.post('/v1/notifications/read-all');
  },
};
