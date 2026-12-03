import api from './api';
import {
  InventorySummary,
  StockFilterParams,
  PagedStockResult,
  MaterialStockDetail,
  MaterialLedgerStatement,
  GlobalTransactionResult,
  ReconcileResult,
  ReconcileRun,
  MaterialBatch,
} from '@/types/inventory';

export const inventoryApi = {
  getSummary: async (): Promise<InventorySummary> => {
    const res = await api.get('/v1/inventory/summary');
    return res.data?.data || res.data;
  },

  getStockList: async (params?: StockFilterParams): Promise<PagedStockResult> => {
    const res = await api.get('/v1/inventory/stock', { params });
    return res.data?.data || res.data;
  },

  getMaterialDetail: async (materialId: string): Promise<MaterialStockDetail> => {
    const res = await api.get(`/v1/inventory/materials/${materialId}`);
    return res.data?.data || res.data;
  },

  getMaterialLedger: async (
    materialId: string,
    params?: { from?: string; to?: string; type?: string }
  ): Promise<MaterialLedgerStatement> => {
    const res = await api.get(`/v1/inventory/materials/${materialId}/ledger`, { params });
    return res.data?.data || res.data;
  },

  getGlobalTransactions: async (params?: {
    materialId?: string;
    categoryId?: string;
    type?: string;
    from?: string;
    to?: string;
    requestNo?: string;
    performedBy?: string;
    page?: number;
    pageSize?: number;
  }): Promise<GlobalTransactionResult> => {
    const res = await api.get('/v1/inventory/transactions', { params });
    return res.data?.data || res.data;
  },

  reconcile: async (): Promise<ReconcileResult> => {
    const res = await api.post('/v1/inventory/reconcile');
    return res.data?.data || res.data;
  },

  getReconcileRuns: async (): Promise<ReconcileRun[]> => {
    const res = await api.get('/v1/inventory/reconcile/runs');
    return res.data?.data || res.data;
  },

  getMaterialBatches: async (materialId: string): Promise<MaterialBatch[]> => {
    const res = await api.get(`/v1/inventory/materials/${materialId}/batches`);
    return res.data?.data || res.data;
  },

  getExpiredBatches: async (): Promise<MaterialBatch[]> => {
    const res = await api.get('/v1/inventory/batches/expired');
    return res.data?.data || res.data;
  },

  getExpiringBatches: async (days: number = 7): Promise<MaterialBatch[]> => {
    const res = await api.get('/v1/inventory/batches/expiring', { params: { days } });
    return res.data?.data || res.data;
  },

  releaseBatch: async (batchId: string, remarks?: string): Promise<MaterialBatch> => {
    const res = await api.post(`/v1/inventory/batches/${batchId}/release`, { remarks });
    return res.data?.data || res.data;
  },

  disposeBatch: async (batchId: string, quantity: number, reason: string): Promise<MaterialBatch> => {
    const res = await api.post(`/v1/inventory/batches/${batchId}/dispose`, { quantity, reason });
    return res.data?.data || res.data;
  },
};
