export interface GateAllocatedBatch {
  allocationId: string;
  batchId: string;
  batchNo: string;
  manufacturedDate?: string | null;
  expiryDate?: string | null;
  storageLocationCode?: string | null;
  storageLocationName?: string | null;
  allocatedQuantity: number;
}

export interface GateLookupItem {
  requestItemId: string;
  materialId: string;
  materialCode: string;
  materialName: string;
  unitAbbreviation: string;
  requestedQuantity: number;
  approvedQuantity: number;
  confirmedQuantity?: number | null;
  availableStock?: number | null;
  stockSufficient: boolean;
  allocatedBatches?: GateAllocatedBatch[] | null;
}

export interface GateApprovalSummary {
  approverName: string;
  action: string;
  remarks?: string | null;
  approvedAt: string;
}

export interface GateTransactionDetail {
  id: string;
  operatorName: string;
  scanMethod: string;
  vehicleNumber?: string | null;
  driverName?: string | null;
  confirmedAt: string;
  remarks?: string | null;
}

export interface GateBlockReason {
  code: string;
  message: string;
}

export interface GateLookupResponse {
  requestId: string;
  requestNo: string;
  type: 'IN' | 'OUT';
  status: string;
  rowVersion: number;
  allowedAction: 'CONFIRM_IN' | 'CONFIRM_OUT' | 'NONE';
  blockReason?: GateBlockReason | null;
  requesterId?: string;
  requesterName?: string;
  supplierName?: string | null;
  destination?: string | null;
  vehicleNumber?: string | null;
  driverName?: string | null;
  reason?: string;
  requestedAt?: string;
  completedAt?: string | null;
  approvedAt?: string | null;
  approvalSummary?: GateApprovalSummary | null;
  gateTransaction?: GateTransactionDetail | null;
  items?: GateLookupItem[] | null;
}

export interface ConfirmGateItemDto {
  requestItemId: string;
  confirmedQuantity: number;
}

export interface ConfirmGateDto {
  requestNo: string;
  rowVersion: number;
  scanMethod: 'QR' | 'MANUAL';
  vehicleNumber?: string | null;
  driverName?: string | null;
  remarks?: string | null;
  items: ConfirmGateItemDto[];
}

export interface ConfirmedItemStockResult {
  materialId: string;
  materialCode: string;
  materialName: string;
  unitAbbreviation: string;
  confirmedQuantity: number;
  stockBefore: number;
  stockAfter: number;
}

export interface ConfirmGateResult {
  requestId: string;
  requestNo: string;
  requestType: 'IN' | 'OUT';
  status: string;
  confirmedAt: string;
  operatorName: string;
  scanMethod: string;
  itemStockChanges: ConfirmedItemStockResult[];
}

export interface GateReadyItem {
  requestId: string;
  requestNo: string;
  requestType: 'IN' | 'OUT';
  status: string;
  requesterName: string;
  supplierOrDestination?: string | null;
  vehicleNumber?: string | null;
  driverName?: string | null;
  itemCount: number;
  totalQuantity: number;
  approvedAt?: string | null;
  rowVersion: number;
}

export interface GateReadyFilterParams {
  requestType?: string;
  search?: string;
  page?: number;
  pageSize?: number;
}

export interface GateHistoryItem {
  gateTransactionId: string;
  requestId: string;
  requestNo: string;
  requestType: 'IN' | 'OUT';
  scanMethod: string;
  gateOperatorName: string;
  vehicleNumber?: string | null;
  driverName?: string | null;
  confirmedAt: string;
  remarks?: string | null;
  itemCount: number;
  totalConfirmedQuantity: number;
}

export interface GateHistoryFilterParams {
  requestType?: string;
  dateFrom?: string;
  dateTo?: string;
  page?: number;
  pageSize?: number;
}

export interface GateSummary {
  readyNowCount: number;
  completedTodayInCount: number;
  completedTodayOutCount: number;
  averageTimeToGateMinutes: number;
}
