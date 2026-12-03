export type StockStatusType = 'OUT_OF_STOCK' | 'LOW' | 'OVERSTOCK' | 'OK';

export interface InventorySummary {
  activeMaterialsCount: number;
  lowStockCount: number;
  outOfStockCount: number;
  overstockCount: number;
  movementsTodayInCount: number;
  movementsTodayOutCount: number;
  lastMovementAt: string | null;
}

export interface StockFilterParams {
  search?: string;
  categoryId?: string;
  status?: string;
  includeInactive?: boolean;
  sortBy?: string;
  sortDescending?: boolean;
  page?: number;
  pageSize?: number;
}

export interface StockItem {
  materialId: string;
  materialCode: string;
  materialName: string;
  categoryId: string;
  categoryName: string;
  unitId: string;
  unitName: string;
  unitAbbreviation: string;
  quantityOnHand: number;
  reservedQuantity: number;
  availableQuantity: number;
  minimumStock: number;
  maximumStock: number | null;
  status: StockStatusType;
  lastMovementAt: string | null;
  pendingOutQuantity: number;
  pendingInQuantity: number;
  isActive: boolean;
}

export interface PagedStockResult {
  items: StockItem[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface MaterialMovement {
  id: string;
  seq: number;
  transactionType: 'IN' | 'OUT' | 'ADJUSTMENT';
  quantity: number;
  quantityBefore: number;
  quantityAfter: number;
  requestId: string | null;
  requestNo: string | null;
  performedById: string;
  performedByName: string;
  createdAt: string;
}

export interface DailyMovementCount {
  date: string;
  inCount: number;
  outCount: number;
  adjustmentCount: number;
}

export interface MaterialStockDetail {
  materialId: string;
  materialCode: string;
  materialName: string;
  description: string | null;
  isActive: boolean;
  categoryId: string;
  categoryName: string;
  unitId: string;
  unitName: string;
  unitAbbreviation: string;
  minimumStock: number;
  maximumStock: number | null;
  quantityOnHand: number;
  status: StockStatusType;
  lastMovements: MaterialMovement[];
  dailyMovementCounts: DailyMovementCount[];
  batches?: MaterialBatch[];
}

export interface MaterialBatch {
  id: string;
  materialId: string;
  materialCode: string;
  materialName: string;
  unitAbbreviation: string;
  batchNo: string;
  supplierBatchRef: string | null;
  status: 'AVAILABLE' | 'QUARANTINE' | 'EXPIRED' | 'DEPLETED' | 'DISPOSED' | 'LEGACY';
  manufacturedDate: string | null;
  expiryDate: string | null;
  quantityOnHand: number;
  reservedQuantity?: number;
  availableQuantity?: number;
  storageLocationId: string | null;
  storageLocationName: string | null;
  storageLocationCode: string | null;
  sourceRequestId: string | null;
  sourceRequestNo: string | null;
  createdAt: string;
}

export interface LedgerRow {
  id: string;
  seq: number;
  createdAt: string;
  transactionType: 'IN' | 'OUT' | 'ADJUSTMENT' | 'WASTAGE';
  quantity: number;
  quantityBefore: number;
  quantityAfter: number;
  runningBalance: number;
  requestId: string | null;
  requestNo: string | null;
  performedById: string;
  performedByName: string;
  chainBreak: boolean;
}

export interface MaterialLedgerStatement {
  materialId: string;
  materialCode: string;
  materialName: string;
  unitAbbreviation: string;
  from: string | null;
  to: string | null;
  openingBalance: number;
  closingBalance: number;
  totalIn: number;
  totalOut: number;
  totalAdjustment: number;
  rows: LedgerRow[];
}

export interface UnitTotal {
  unitAbbreviation: string;
  totalIn: number;
  totalOut: number;
  totalAdjustment: number;
}

export interface GlobalTransaction {
  id: string;
  seq: number;
  createdAt: string;
  materialId: string;
  materialCode: string;
  materialName: string;
  categoryName: string;
  unitAbbreviation: string;
  transactionType: 'IN' | 'OUT' | 'ADJUSTMENT' | 'WASTAGE';
  quantity: number;
  quantityBefore: number;
  quantityAfter: number;
  requestId: string | null;
  requestNo: string | null;
  performedById: string;
  performedByName: string;
}

export interface GlobalTransactionResult {
  items: GlobalTransaction[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  inCount: number;
  outCount: number;
  adjustmentCount: number;
  unitTotals: UnitTotal[];
}

export interface ReconcileProblem {
  materialId: string;
  materialCode: string;
  materialName: string;
  unitAbbreviation: string;
  stockQuantity: number;
  ledgerBalance: number;
  difference: number;
  problemType: 'BALANCE_MISMATCH' | 'CHAIN_BREAK' | 'NEGATIVE_STOCK' | 'MISSING_STOCK_ROW' | 'ORPHAN_STOCK_ROW' | 'BATCH_BALANCE_MISMATCH' | 'RESERVATION_EXCESS' | 'RESERVATION_DRIFT';
  description: string;
  firstBrokenSeq?: number | null;
}

export interface ReconcileResult {
  checkedMaterials: number;
  mismatchCount: number;
  status: 'CLEAN' | 'MISMATCHES';
  reconciledAt: string;
  problems: ReconcileProblem[];
}

export interface ReconcileRun {
  id: string;
  runAt: string;
  runBy: string;
  status: 'CLEAN' | 'MISMATCHES';
  checkedMaterials: number;
  mismatchCount: number;
}
