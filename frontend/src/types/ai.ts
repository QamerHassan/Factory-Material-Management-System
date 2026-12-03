export interface AiServiceStatus {
  status: string; // "healthy" | "degraded"
  model: string;
  version: string;
  uptimeSeconds?: number;
  advisoryNote: string;
}

export interface AiForecastPoint {
  date: string;
  predictedDemand: number;
  lowerConfidence: number;
  upperConfidence: number;
}

export interface AiForecastResponse {
  materialId: string;
  materialCode: string;
  materialName: string;
  unitAbbreviation: string;
  currentStock: number;
  historicalDaysUsed: number;
  avgDailyConsumption: number;
  trend: string; // "increasing" | "decreasing" | "stable"
  projectedStockoutDays?: number | null;
  forecastPoints: AiForecastPoint[];
  method: string;
  confidenceScore: number;
  advisoryNote: string;
}

export interface AiReorderSuggestionItem {
  materialId: string;
  materialCode: string;
  materialName: string;
  categoryName: string;
  unitAbbreviation: string;
  quantityOnHand: number;
  minimumStock: number;
  maximumStock: number;
  pendingInQuantity: number;
  pendingOutQuantity: number;
  effectiveStock: number;
  stockStatus: string;
  suggestedReorderQuantity: number;
  priority: 'CRITICAL' | 'HIGH' | 'MEDIUM' | 'LOW';
  reason: string;
  daysOfStockRemaining?: number | null;
}

export interface AiReorderSuggestionsResponse {
  generatedAt: string;
  totalMaterialsEvaluated: number;
  suggestionsCount: number;
  suggestions: AiReorderSuggestionItem[];
  advisoryNote: string;
}

export interface AiAnomalyItem {
  transactionId?: string | null;
  timestamp: string;
  transactionType: string;
  quantity: number;
  zScore: number;
  isAnomaly: boolean;
  explanation: string;
}

export interface AiMaterialAnomalyResult {
  materialId: string;
  materialCode: string;
  materialName: string;
  unitAbbreviation: string;
  meanQuantity: number;
  stdQuantity: number;
  transactionCount: number;
  anomaliesDetected: number;
  riskLevel: 'LOW' | 'MEDIUM' | 'HIGH';
  anomalies: AiAnomalyItem[];
}

export interface AiAnomalyCheckResponse {
  evaluatedAt: string;
  materialsEvaluated: number;
  results: AiMaterialAnomalyResult[];
  advisoryNote: string;
}

export interface AiRequestHintRequest {
  requestId: string;
}

export interface AiRequestHintResponse {
  materialId: string;
  requestType: string;
  requestedQuantity: number;
  currentStock: number;
  projectedStockAfter: number;
  historicalAvgDailyDemand?: number | null;
  isUnusuallyHigh: boolean;
  isStockoutRisk: boolean;
  recommendation: 'APPROVE' | 'FLAG_FOR_REVIEW' | 'WARN_STOCKOUT' | 'NORMAL';
  message: string;
  advisoryNote: string;
}
