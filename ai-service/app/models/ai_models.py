"""
Pydantic models for the AI service request/response schemas.
All quantities are per-material (single unit) — no cross-unit sums.
"""

from __future__ import annotations
from datetime import datetime
from typing import List, Optional
from pydantic import BaseModel, Field


# ─── Shared ───────────────────────────────────────────────────────────────────

class TransactionPoint(BaseModel):
    """A single historical inventory transaction for one material."""
    date: str = Field(..., description="ISO 8601 date string, e.g. 2026-01-15")
    transaction_type: str = Field(..., description="IN | OUT | ADJUSTMENT")
    quantity: float = Field(..., ge=0)
    quantity_after: float = Field(..., description="Running balance after transaction")


# ─── /forecast ───────────────────────────────────────────────────────────────

class ForecastRequest(BaseModel):
    material_id: str
    material_code: str
    unit_abbreviation: str
    current_stock: float
    minimum_stock: float
    history: List[TransactionPoint] = Field(
        ..., description="Historical transactions (newest first or oldest first)"
    )
    forecast_days: int = Field(default=30, ge=7, le=365)


class ForecastPoint(BaseModel):
    date: str                  # yyyy-MM-dd
    predicted_out: float
    lower_bound: float
    upper_bound: float


class ForecastResponse(BaseModel):
    model_config = {"protected_namespaces": ()}

    material_id: str
    material_code: str
    unit_abbreviation: str
    forecast_days: int
    model_version: str
    confidence: float          # 0.0 – 1.0
    avg_daily_out: float
    avg_daily_in: float
    estimated_days_until_stockout: Optional[int] = None
    points: List[ForecastPoint]
    advisory_note: str


# ─── /reorder-suggestions ─────────────────────────────────────────────────────

class MaterialSummary(BaseModel):
    material_id: str
    material_code: str
    material_name: str
    unit_abbreviation: str
    current_stock: float
    minimum_stock: float
    maximum_stock: Optional[float] = None
    avg_daily_out_30d: float   # pre-computed by .NET (avoids re-passing full history)
    stock_status: str          # OK | LOW | OUT_OF_STOCK | OVERSTOCK


class ReorderSuggestionsRequest(BaseModel):
    materials: List[MaterialSummary]


class ReorderSuggestion(BaseModel):
    material_id: str
    material_code: str
    material_name: str
    unit_abbreviation: str
    current_stock: float
    suggested_reorder_quantity: float
    priority: str              # CRITICAL | HIGH | MEDIUM | LOW
    estimated_days_coverage: Optional[float] = None
    reason: str


class ReorderSuggestionsResponse(BaseModel):
    generated_at: str
    suggestion_count: int
    suggestions: List[ReorderSuggestion]
    advisory_note: str


# ─── /anomalies ───────────────────────────────────────────────────────────────

class AnomalyCheckRequest(BaseModel):
    material_id: str
    material_code: str
    material_name: str
    unit_abbreviation: str
    history: List[TransactionPoint]


class AnomalyItem(BaseModel):
    anomaly_type: str          # SPIKE_OUT | SPIKE_IN | UNUSUAL_FREQUENCY | REPEATED_ADJUSTMENT | NEGATIVE_BALANCE_RISK | IDLE
    severity: str              # HIGH | MEDIUM | LOW
    score: float               # 0.0 – 1.0
    date: Optional[str] = None
    explanation: str
    reference_transaction_type: Optional[str] = None


class AnomalyResponse(BaseModel):
    material_id: str
    material_code: str
    unit_abbreviation: str
    anomaly_count: int
    anomalies: List[AnomalyItem]
    overall_risk: str          # CLEAN | LOW_RISK | MEDIUM_RISK | HIGH_RISK
    advisory_note: str


# ─── /request-hint ────────────────────────────────────────────────────────────

class RequestHintRequest(BaseModel):
    material_id: str
    material_code: str
    material_name: str
    unit_abbreviation: str
    request_type: str          # IN | OUT
    requested_quantity: float
    current_stock: float
    minimum_stock: float
    maximum_stock: Optional[float] = None
    avg_daily_out_30d: Optional[float] = None
    pending_in_quantity: float
    pending_out_quantity: float


class RequestHintResponse(BaseModel):
    material_id: str
    hint_level: str            # INFO | WARNING | CAUTION
    hint: str
    advisory_note: str


# ─── /status ─────────────────────────────────────────────────────────────────

class StatusResponse(BaseModel):
    status: str
    version: str
    models_loaded: bool
    capabilities: List[str]
