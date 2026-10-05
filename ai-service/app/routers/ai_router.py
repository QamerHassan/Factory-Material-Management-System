"""
AI insights router — all endpoints are advisory only.
The .NET backend calls these; the browser NEVER calls this service directly.
"""

from __future__ import annotations

from fastapi import APIRouter, HTTPException
from app.models.ai_models import (
    AnomalyCheckRequest, AnomalyResponse,
    ForecastRequest, ForecastResponse,
    ReorderSuggestionsRequest, ReorderSuggestionsResponse,
    RequestHintRequest, RequestHintResponse,
    StatusResponse,
)
from app.services.ai_service import (
    compute_forecast,
    compute_reorder_suggestions,
    compute_anomalies,
    compute_request_hint,
)

router = APIRouter(prefix="/ai", tags=["AI Insights"])

_VERSION = "1.0.0"


@router.get("/status", response_model=StatusResponse, summary="AI service health and capabilities")
def get_status() -> StatusResponse:
    """
    Returns service health and available capabilities.
    Used by the .NET backend to verify AI is online before calling other endpoints.
    """
    return StatusResponse(
        status="healthy",
        version=_VERSION,
        models_loaded=True,
        capabilities=["forecast", "reorder-suggestions", "anomalies", "request-hint"],
    )


@router.post(
    "/forecast",
    response_model=ForecastResponse,
    summary="Demand forecast for a single material (advisory)",
)
def forecast(req: ForecastRequest) -> ForecastResponse:
    """
    Returns a statistical demand forecast for one material.
    - NEVER changes inventory stock.
    - NEVER creates requests or transactions.
    - All quantities are in the material's own unit (no cross-unit sums).
    """
    if not req.history:
        raise HTTPException(
            status_code=422,
            detail="At least one historical transaction point is required for forecasting.",
        )
    return compute_forecast(req)


@router.post(
    "/reorder-suggestions",
    response_model=ReorderSuggestionsResponse,
    summary="Reorder suggestions for a list of materials (advisory)",
)
def reorder_suggestions(req: ReorderSuggestionsRequest) -> ReorderSuggestionsResponse:
    """
    Returns prioritised reorder suggestions per material.
    - Only materials in LOW or OUT_OF_STOCK status (or <30d coverage) are included.
    - OVERSTOCK materials are never suggested for reorder.
    - Each material is evaluated independently — no cross-unit quantity sums.
    """
    if not req.materials:
        raise HTTPException(status_code=422, detail="At least one material summary is required.")
    return compute_reorder_suggestions(req)


@router.post(
    "/anomalies",
    response_model=AnomalyResponse,
    summary="Anomaly detection for a single material's history (advisory)",
)
def detect_anomalies(req: AnomalyCheckRequest) -> AnomalyResponse:
    """
    Detects statistical anomalies (spikes, unusual frequency, repeated adjustments, idle stock).
    - Advisory only. Never rejects or modifies a transaction.
    - Per-material. No cross-unit comparison.
    """
    return compute_anomalies(req)


@router.post(
    "/request-hint",
    response_model=RequestHintResponse,
    summary="Real-time advisory hint when submitting a request (advisory)",
)
def request_hint(req: RequestHintRequest) -> RequestHintResponse:
    """
    Returns a contextual advisory hint for a pending IN/OUT request.
    Helps employees understand stock impact before submitting.
    - NEVER blocks the request.
    - NEVER changes stock.
    """
    return compute_request_hint(req)
