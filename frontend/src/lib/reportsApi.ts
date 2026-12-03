import { api } from './api';
import {
  DashboardSummary,
  MovementReportFilterParams,
  MovementReportResult,
  StockReportResult,
  RequestReportFilterParams,
  RequestReportResult,
  AuditLogFilterParams,
  PagedAuditLogResult,
} from '@/types/reports';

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

// Helper to trigger browser download of a Blob file
const downloadBlob = (data: Blob, defaultFilename: string) => {
  const url = window.URL.createObjectURL(data);
  const a = document.createElement('a');
  a.href = url;
  a.download = defaultFilename;
  document.body.appendChild(a);
  a.click();
  window.URL.revokeObjectURL(url);
  document.body.removeChild(a);
};

export const reportsApi = {
  // ── Dashboard Analytics ──────────────────────────────────────────────────
  getDashboardSummary: async (): Promise<DashboardSummary> => {
    const res = await api.get('/v1/reports/dashboard');
    return res.data?.data || res.data;
  },

  // ── Movement (IN/OUT) Report ─────────────────────────────────────────────
  getMovementReport: async (params?: MovementReportFilterParams): Promise<MovementReportResult> => {
    const res = await api.get(`/v1/reports/movements${toQueryString(params as Record<string, unknown>)}`);
    return res.data?.data || res.data;
  },

  // ── Stock Snapshot Report ────────────────────────────────────────────────
  getStockReport: async (): Promise<StockReportResult> => {
    const res = await api.get('/v1/reports/stock');
    return res.data?.data || res.data;
  },

  // ── Material Request Summary Report ──────────────────────────────────────
  getRequestReport: async (params?: RequestReportFilterParams): Promise<RequestReportResult> => {
    const res = await api.get(`/v1/reports/requests${toQueryString(params as Record<string, unknown>)}`);
    return res.data?.data || res.data;
  },

  // ── Audit Logs ───────────────────────────────────────────────────────────
  getAuditLogs: async (params?: AuditLogFilterParams): Promise<PagedAuditLogResult> => {
    const res = await api.get(`/v1/audit-logs${toQueryString(params as Record<string, unknown>)}`);
    return res.data?.data || res.data;
  },

  getDistinctActions: async (): Promise<string[]> => {
    const res = await api.get('/v1/audit-logs/actions');
    return res.data?.data || res.data;
  },

  getDistinctEntityNames: async (): Promise<string[]> => {
    const res = await api.get('/v1/audit-logs/entity-names');
    return res.data?.data || res.data;
  },

  // ── CSV Exports ──────────────────────────────────────────────────────────
  exportMovementsCsv: async (params?: MovementReportFilterParams): Promise<void> => {
    const res = await api.get(`/v1/reports/movements/export${toQueryString(params as Record<string, unknown>)}`, {
      responseType: 'blob',
    });
    downloadBlob(new Blob([res.data], { type: 'text/csv;charset=utf-8;' }), `movements-report-${Date.now()}.csv`);
  },

  exportStockCsv: async (): Promise<void> => {
    const res = await api.get('/v1/reports/stock/export', {
      responseType: 'blob',
    });
    downloadBlob(new Blob([res.data], { type: 'text/csv;charset=utf-8;' }), `stock-snapshot-${Date.now()}.csv`);
  },

  exportRequestsCsv: async (params?: RequestReportFilterParams): Promise<void> => {
    const res = await api.get(`/v1/reports/requests/export${toQueryString(params as Record<string, unknown>)}`, {
      responseType: 'blob',
    });
    downloadBlob(new Blob([res.data], { type: 'text/csv;charset=utf-8;' }), `requests-report-${Date.now()}.csv`);
  },
};
