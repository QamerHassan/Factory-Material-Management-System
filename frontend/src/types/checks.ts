export interface PendingCheck {
  id: string;
  requestNo: string;
  requestType: 'IN' | 'OUT';
  requestedBy: string;
  requestedByName: string;
  submittedAt?: string;
  waitingDuration: string;
  waitingMinutes: number;
  itemCount: number;
  supplierName?: string;
  destination?: string;
  vehicleNumber?: string;
  driverName?: string;
}

export interface CheckDetailItem {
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
  stockWarning: boolean;
}

export interface InspectionDetail {
  id: string;
  requestId: string;
  checkedBy: string;
  checkedByName: string;
  result: 'ACCEPTED' | 'REJECTED';
  remarks?: string;
  checkedAt: string;
}

export interface CheckDetail {
  id: string;
  requestNo: string;
  requestType: 'IN' | 'OUT';
  status: string;
  requestedBy: string;
  requestedByName: string;
  supplierId?: string;
  supplierName?: string;
  destination?: string;
  vehicleId?: string;
  vehicleNumber?: string;
  driverId?: string;
  driverName?: string;
  reason?: string;
  requestedAt: string;
  submittedAt?: string;
  rowVersion: number;
  items: CheckDetailItem[];
  inspection?: InspectionDetail;
}

export interface CheckItemInput {
  requestItemId: string;
  actualQuantity?: number;
  remarks?: string;
}

export interface SubmitInspectionPayload {
  result: 'ACCEPTED' | 'REJECTED';
  remarks?: string;
  items: CheckItemInput[];
}

export interface InspectionHistory {
  id: string;
  requestId: string;
  requestNo: string;
  requestType: 'IN' | 'OUT';
  requestedByName: string;
  result: 'ACCEPTED' | 'REJECTED';
  remarks?: string;
  checkedAt: string;
  itemCount: number;
}

export interface CheckSummary {
  pendingNow: number;
  acceptedToday: number;
  rejectedToday: number;
  averageWaitingTime: string;
}

export interface PendingCheckFilterParams {
  type?: string;
  search?: string;
  page?: number;
  pageSize?: number;
}

export interface InspectionHistoryFilterParams {
  result?: string;
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}
