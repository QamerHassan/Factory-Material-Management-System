import { RequestInspection, RequestApproval, StatusHistoryEntry } from './requests';

export interface PendingApproval {
  id: string;
  requestNo: string;
  requestType: 'IN' | 'OUT';
  requestedBy: string;
  requestedByName: string;
  submittedAt?: string;
  checkedAt?: string;
  checkedBy?: string;
  checkedByName?: string;
  inspectionResult?: string;
  inspectionRemarks?: string;
  itemCount: number;
  hasVariance: boolean;
  totalVarianceQty: number;
  waitingDuration: string;
  waitingMinutes: number;
  supplierName?: string;
  destination?: string;
  vehicleNumber?: string;
  driverName?: string;
  reason?: string;
  rowVersion: number;
}

export interface ApprovalItem {
  id: string;
  materialId: string;
  materialCode: string;
  materialName: string;
  unitAbbreviation: string;
  requestedQuantity: number;
  actualQuantity?: number;
  varianceQuantity?: number;
  variancePercent?: number;
  remarks?: string;
  availableStock?: number;
  stockWarning?: boolean;
}

export interface ApprovalDetail {
  id: string;
  requestNo: string;
  requestType: 'IN' | 'OUT';
  status: string;
  requestedBy: string;
  requestedByName: string;
  requestedAt: string;
  submittedAt?: string;
  supplierName?: string;
  destination?: string;
  vehicleNumber?: string;
  driverName?: string;
  reason?: string;
  rowVersion: number;
  hasVariance: boolean;
  totalVarianceQty: number;
  items: ApprovalItem[];
  inspection?: RequestInspection;
  approval?: RequestApproval;
  statusHistory: StatusHistoryEntry[];
}

export interface SubmitApprovalPayload {
  action: 'APPROVED' | 'REJECTED';
  remarks?: string;
  rowVersion: number;
}

export interface ApprovalHistoryItem {
  id: string;
  requestId: string;
  requestNo: string;
  requestType: 'IN' | 'OUT';
  requestedByName: string;
  approvedBy: string;
  approvedByName: string;
  action: 'APPROVED' | 'REJECTED';
  remarks?: string;
  createdAt: string;
  itemCount: number;
  hasVariance: boolean;
}

export interface ApprovalSummary {
  pendingCount: number;
  approvedToday: number;
  rejectedToday: number;
  oldestPendingMinutes: number;
  avgWaitMinutes: number;
}

export interface PendingApprovalFilterParams {
  page?: number;
  pageSize?: number;
  search?: string;
  type?: string;
  hasVariance?: boolean;
  from?: string;
  to?: string;
}

export interface ApprovalHistoryFilterParams {
  page?: number;
  pageSize?: number;
  search?: string;
  action?: string;
  from?: string;
  to?: string;
}
