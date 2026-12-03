// ─── Request types ─────────────────────────────────────────────────────────
export type RequestType = 'IN' | 'OUT';

export type RequestStatus =
  | 'DRAFT'
  | 'SUBMITTED'
  | 'PENDING_CHECK'
  | 'REJECTED_CHECK'
  | 'CHECKED'
  | 'PENDING_APPROVAL'
  | 'REJECTED_APPROVAL'
  | 'APPROVED'
  | 'READY_FOR_GATE'
  | 'COMPLETED'
  | 'CANCELLED';

export interface RequestItemInput {
  materialId: string;
  requestedQuantity: number;
  remarks?: string;
}

export interface RequestItem {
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

export interface StatusHistoryEntry {
  id: string;
  fromStatus?: string;
  toStatus: string;
  changedBy?: string;
  changedByName?: string;
  comment?: string;
  changedAt: string;
}

export interface RequestInspection {
  id: string;
  requestId: string;
  checkedBy: string;
  checkedByName: string;
  result: 'ACCEPTED' | 'REJECTED';
  remarks?: string;
  checkedAt: string;
}

export interface RequestApproval {
  id: string;
  requestId: string;
  approvedBy: string;
  approvedByName: string;
  action: 'APPROVED' | 'REJECTED';
  remarks?: string;
  createdAt: string;
}

export interface RequestGate {
  id: string;
  requestId: string;
  gateOperatorId: string;
  gateOperatorName: string;
  gateAction: string;
  scanMethod?: string;
  vehicleNumber?: string;
  driverName?: string;
  confirmedAt: string;
  remarks?: string;
}

export interface MaterialRequest {
  id: string;
  requestNo: string;
  requestType: RequestType;
  status: RequestStatus;
  requestedBy: string;
  requestedByName: string;
  supplierId?: string;
  supplierName?: string;
  vehicleId?: string;
  vehicleNumber?: string;
  driverId?: string;
  driverName?: string;
  destination?: string;
  reason?: string;
  requestedAt: string;
  submittedAt?: string;
  completedAt?: string;
  createdAt: string;
  updatedAt: string;
  rowVersion: number;
  qrValue?: string;
  items: RequestItem[];
  statusHistory: StatusHistoryEntry[];
  inspection?: RequestInspection;
  approval?: RequestApproval;
  gate?: RequestGate;
}

export interface CreateRequestPayload {
  requestType: RequestType;
  supplierId?: string;
  destination?: string;
  vehicleId?: string;
  driverId?: string;
  reason?: string;
  items: RequestItemInput[];
}

export interface UpdateRequestPayload {
  supplierId?: string;
  destination?: string;
  vehicleId?: string;
  driverId?: string;
  reason?: string;
  items: RequestItemInput[];
}

export interface RequestFilterParams {
  type?: RequestType;
  status?: RequestStatus;
  from?: string;
  to?: string;
  materialId?: string;
  search?: string;
  mine?: boolean;
  page?: number;
  pageSize?: number;
  sortBy?: string;
  sortDescending?: boolean;
}

export interface RequestSummary {
  draft: number;
  submitted: number;
  pendingCheck: number;
  checked: number;
  pendingApproval: number;
  approved: number;
  readyForGate: number;
  completed: number;
  cancelled: number;
  rejectedCheck: number;
  rejectedApproval: number;
  totalIn: number;
  totalOut: number;
}

// ─── Notification types ────────────────────────────────────────────────────
export interface Notification {
  id: string;
  title: string;
  message: string;
  notificationType?: string;
  isRead: boolean;
  createdAt: string;
}
