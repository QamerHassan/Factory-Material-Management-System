// TypeScript definitions for Phase 8 Reports & Audit Logs

export interface AuditLogItem {
  id: string;
  action: string;
  entityName: string;
  entityId: string | null;
  oldValues: string | null;
  newValues: string | null;
  ipAddress: string | null;
  userId: string | null;
  userName: string | null;
  createdAt: string;
}

export interface AuditLogFilterParams {
  action?: string;
  entityName?: string;
  userId?: string;
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

export interface PagedAuditLogResult {
  items: AuditLogItem[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface MovementReportRow {
  transactionId: string;
  seq: number;
  requestNo: string;
  transactionType: 'IN' | 'OUT' | 'ADJUSTMENT';
  materialCode: string;
  materialName: string;
  unitAbbreviation: string;
  categoryName: string;
  quantity: number;
  quantityBefore: number;
  quantityAfter: number;
  performedByName: string;
  createdAt: string;
}

export interface MovementReportFilterParams {
  from?: string;
  to?: string;
  type?: string;
  categoryId?: string;
  materialId?: string;
  page?: number;
  pageSize?: number;
}

export interface MovementReportResult {
  items: MovementReportRow[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  totalInCount: number;
  totalOutCount: number;
  totalTransactions: number;
  filteredMaterialTotalIn?: number;
  filteredMaterialTotalOut?: number;
  filteredMaterialUnit?: string;
  totalIn?: number;
  totalOut?: number;
}

export interface StockReportRow {
  materialCode: string;
  materialName: string;
  categoryName: string;
  unitAbbreviation: string;
  currentStock: number;
  minimumStock: number;
  maximumStock: number | null;
  stockStatus: 'OK' | 'LOW' | 'OUT_OF_STOCK' | 'OVERSTOCK';
  lastMovementAt: string;
}

export interface StockReportResult {
  items: StockReportRow[];
  totalMaterials: number;
  lowStockCount: number;
  outOfStockCount: number;
  overStockCount: number;
  generatedAt: string;
}

export interface RequestReportRow {
  requestNo: string;
  requestType: string;
  status: string;
  requestedByName: string;
  materialName: string;
  requestedQty: number;
  actualQty: number | null;
  confirmedQty: number | null;
  requestedAt: string;
  completedAt: string | null;
}

export interface RequestReportFilterParams {
  from?: string;
  to?: string;
  type?: string;
  status?: string;
  page?: number;
  pageSize?: number;
}

export interface RequestReportResult {
  items: RequestReportRow[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  totalIn: number;
  totalOut: number;
  totalCompleted: number;
  totalRejected: number;
}

export interface DailyActivityPoint {
  date: string;
  inCount: number;
  outCount: number;
}

export interface TopMaterialMovement {
  materialCode: string;
  materialName: string;
  unitAbbreviation: string;
  totalIn: number;
  totalOut: number;
  movementCount: number;
}

export interface DashboardSummary {
  totalRequestsToday: number;
  totalRequestsThisMonth: number;
  pendingCheckCount: number;
  pendingApprovalCount: number;
  readyForGateCount: number;
  completedToday: number;
  rejectedToday: number;
  activeMaterials: number;
  lowStockMaterials: number;
  outOfStockMaterials: number;
  overstockMaterials: number;
  movementsTodayInCount: number;
  movementsTodayOutCount: number;
  last7DaysActivity: DailyActivityPoint[];
  topMaterialsThisMonth: TopMaterialMovement[];
}
