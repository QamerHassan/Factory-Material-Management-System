"""
AI computation service — pure advisory, stateless logic.

Rules:
- NEVER writes to any database.
- NEVER approves/rejects requests.
- NEVER changes stock quantities.
- All calculations are per-material (single unit). No cross-unit sums.
"""

from __future__ import annotations

import math
from datetime import datetime, timedelta
from typing import List, Optional, Tuple

from app.models.ai_models import (
    AnomalyCheckRequest, AnomalyItem, AnomalyResponse,
    ForecastPoint, ForecastRequest, ForecastResponse,
    MaterialSummary, ReorderSuggestion, ReorderSuggestionsRequest, ReorderSuggestionsResponse,
    RequestHintRequest, RequestHintResponse,
    TransactionPoint,
)

_AI_VERSION = "1.0.0-statistical"


# ─── Internal helpers ──────────────────────────────────────────────────────────

def _parse_date(d: str) -> datetime:
    """Lenient ISO date parser."""
    for fmt in ("%Y-%m-%dT%H:%M:%S", "%Y-%m-%dT%H:%M:%SZ", "%Y-%m-%d"):
        try:
            return datetime.strptime(d[:len(fmt.replace("T", " "))], fmt)
        except ValueError:
            continue
    try:
        return datetime.fromisoformat(d[:19])
    except Exception:
        return datetime.utcnow()


def _daily_buckets(history: List[TransactionPoint]) -> Tuple[dict, dict]:
    """
    Aggregate transactions into per-day IN and OUT buckets.
    Returns (daily_in: {date_str: qty}, daily_out: {date_str: qty})
    """
    daily_in: dict = {}
    daily_out: dict = {}
    for tx in history:
        d = _parse_date(tx.date).strftime("%Y-%m-%d")
        if tx.transaction_type.upper() == "IN":
            daily_in[d] = daily_in.get(d, 0.0) + tx.quantity
        elif tx.transaction_type.upper() == "OUT":
            daily_out[d] = daily_out.get(d, 0.0) + tx.quantity
    return daily_in, daily_out


def _mean(values: list) -> float:
    return sum(values) / len(values) if values else 0.0


def _std(values: list, mean: Optional[float] = None) -> float:
    if len(values) < 2:
        return 0.0
    m = mean if mean is not None else _mean(values)
    variance = sum((v - m) ** 2 for v in values) / len(values)
    return math.sqrt(variance)


# ─── Forecast ─────────────────────────────────────────────────────────────────

def compute_forecast(req: ForecastRequest) -> ForecastResponse:
    """
    Simple exponential-smoothed forecast.
    Advisory only — the frontend must display this as a hint, never as a confirmed quantity.
    """
    history = sorted(req.history, key=lambda t: t.date)
    daily_in, daily_out = _daily_buckets(history)

    out_values = list(daily_out.values()) or [0.0]
    in_values  = list(daily_in.values())  or [0.0]

    avg_out = _mean(out_values)
    avg_in  = _mean(in_values)
    std_out = _std(out_values, avg_out)

    # Confidence: higher with more data points, capped at 0.92
    n_days = max(len(daily_out), len(daily_in))
    raw_conf = min(0.92, n_days / 90.0) if n_days > 0 else 0.1
    confidence = round(raw_conf, 2)

    # Generate forecast points
    today = datetime.utcnow().date()
    points: List[ForecastPoint] = []
    running = req.current_stock

    for i in range(1, req.forecast_days + 1):
        d = today + timedelta(days=i)
        pred = max(0.0, avg_out)
        lower = max(0.0, pred - std_out)
        upper = pred + std_out
        running -= pred
        points.append(ForecastPoint(
            date=d.isoformat(),
            predicted_out=round(pred, 4),
            lower_bound=round(lower, 4),
            upper_bound=round(upper, 4),
        ))

    # Estimated stockout
    if avg_out > 0:
        days_until_out = int(req.current_stock / avg_out)
    else:
        days_until_out = None

    # Advisory note
    if days_until_out is not None and days_until_out <= 7:
        note = f"⚠️ Advisory: Stock may be depleted within ~{days_until_out} day(s). Consider initiating an IN request."
    elif req.current_stock <= req.minimum_stock:
        note = "⚠️ Advisory: Current stock is at or below minimum threshold."
    else:
        note = "ℹ️ Advisory: Stock levels appear sufficient for the forecast period based on historical usage."

    return ForecastResponse(
        material_id=req.material_id,
        material_code=req.material_code,
        unit_abbreviation=req.unit_abbreviation,
        forecast_days=req.forecast_days,
        model_version=_AI_VERSION,
        confidence=confidence,
        avg_daily_out=round(avg_out, 4),
        avg_daily_in=round(avg_in, 4),
        estimated_days_until_stockout=days_until_out,
        points=points,
        advisory_note=note,
    )


# ─── Reorder Suggestions ──────────────────────────────────────────────────────

def compute_reorder_suggestions(req: ReorderSuggestionsRequest) -> ReorderSuggestionsResponse:
    """
    Produce reorder suggestions per material.
    NEVER cross-unit: each material is handled individually.
    """
    suggestions: List[ReorderSuggestion] = []
    now = datetime.utcnow().isoformat()

    for m in req.materials:
        # Only suggest if stock is critical or low
        if m.stock_status not in ("OUT_OF_STOCK", "LOW", "OK"):
            continue  # OVERSTOCK → no suggestion
        if m.stock_status == "OK" and m.avg_daily_out_30d <= 0:
            continue

        # Coverage in days
        if m.avg_daily_out_30d > 0:
            coverage = m.current_stock / m.avg_daily_out_30d
        else:
            coverage = None

        # Skip OK materials with >30 days coverage
        if m.stock_status == "OK" and coverage is not None and coverage > 30:
            continue

        # Suggested quantity: fill to maximum or 30-day supply
        if m.maximum_stock:
            suggested = max(0.0, m.maximum_stock - m.current_stock)
        elif m.avg_daily_out_30d > 0:
            suggested = round(m.avg_daily_out_30d * 30 - m.current_stock, 4)
        else:
            suggested = max(0.0, m.minimum_stock * 2 - m.current_stock)

        suggested = max(0.0, suggested)

        if m.stock_status == "OUT_OF_STOCK":
            priority = "CRITICAL"
            reason = "Stock is at zero. Immediate replenishment required."
        elif m.stock_status == "LOW":
            priority = "HIGH"
            reason = f"Stock below minimum threshold ({m.minimum_stock} {m.unit_abbreviation})."
        elif coverage is not None and coverage < 14:
            priority = "MEDIUM"
            reason = f"~{round(coverage, 1)} day(s) of stock remaining at current usage."
        else:
            priority = "LOW"
            reason = "Proactive replenishment suggested based on usage trend."

        suggestions.append(ReorderSuggestion(
            material_id=m.material_id,
            material_code=m.material_code,
            material_name=m.material_name,
            unit_abbreviation=m.unit_abbreviation,
            current_stock=m.current_stock,
            suggested_reorder_quantity=round(suggested, 4),
            priority=priority,
            estimated_days_coverage=round(coverage, 1) if coverage is not None else None,
            reason=reason,
        ))

    # Sort: CRITICAL > HIGH > MEDIUM > LOW
    priority_order = {"CRITICAL": 0, "HIGH": 1, "MEDIUM": 2, "LOW": 3}
    suggestions.sort(key=lambda s: priority_order.get(s.priority, 9))

    return ReorderSuggestionsResponse(
        generated_at=now,
        suggestion_count=len(suggestions),
        suggestions=suggestions,
        advisory_note="These are advisory suggestions only. Create an official IN request to initiate procurement.",
    )


# ─── Anomaly Detection ────────────────────────────────────────────────────────

def compute_anomalies(req: AnomalyCheckRequest) -> AnomalyResponse:
    """
    Statistical anomaly detection for a single material's transaction history.
    Uses Z-score (>2.5σ) for spike detection, plus rule-based checks.
    """
    history = sorted(req.history, key=lambda t: t.date)
    daily_in, daily_out = _daily_buckets(history)
    anomalies: List[AnomalyItem] = []

    # 1. Spike detection (OUT)
    out_vals = list(daily_out.values())
    if len(out_vals) >= 3:
        mu = _mean(out_vals)
        sigma = _std(out_vals, mu)
        if sigma > 0:
            for date_str, qty in daily_out.items():
                z = (qty - mu) / sigma
                if z > 2.5:
                    score = min(1.0, z / 5.0)
                    severity = "HIGH" if z > 4 else "MEDIUM"
                    anomalies.append(AnomalyItem(
                        anomaly_type="SPIKE_OUT",
                        severity=severity,
                        score=round(score, 3),
                        date=date_str,
                        explanation=f"OUT quantity {qty:.2f} {req.unit_abbreviation} is {z:.1f}σ above mean ({mu:.2f}).",
                        reference_transaction_type="OUT",
                    ))

    # 2. Spike detection (IN)
    in_vals = list(daily_in.values())
    if len(in_vals) >= 3:
        mu = _mean(in_vals)
        sigma = _std(in_vals, mu)
        if sigma > 0:
            for date_str, qty in daily_in.items():
                z = (qty - mu) / sigma
                if z > 3.0:
                    score = min(1.0, z / 5.0)
                    anomalies.append(AnomalyItem(
                        anomaly_type="SPIKE_IN",
                        severity="MEDIUM",
                        score=round(score, 3),
                        date=date_str,
                        explanation=f"IN quantity {qty:.2f} {req.unit_abbreviation} is {z:.1f}σ above mean ({mu:.2f}).",
                        reference_transaction_type="IN",
                    ))

    # 3. Repeated adjustments
    adj_count = sum(1 for tx in history if tx.transaction_type.upper() == "ADJUSTMENT")
    if adj_count >= 3:
        score = min(1.0, adj_count / 10.0)
        anomalies.append(AnomalyItem(
            anomaly_type="REPEATED_ADJUSTMENT",
            severity="MEDIUM" if adj_count >= 5 else "LOW",
            score=round(score, 3),
            date=None,
            explanation=f"{adj_count} manual stock adjustments detected. Frequent adjustments may indicate discrepancies.",
            reference_transaction_type="ADJUSTMENT",
        ))

    # 4. Unusual frequency — more than 3 transactions on a single day
    day_freq: dict = {}
    for tx in history:
        d = _parse_date(tx.date).strftime("%Y-%m-%d")
        day_freq[d] = day_freq.get(d, 0) + 1
    for date_str, count in day_freq.items():
        if count > 3:
            anomalies.append(AnomalyItem(
                anomaly_type="UNUSUAL_FREQUENCY",
                severity="LOW",
                score=round(min(1.0, count / 8.0), 3),
                date=date_str,
                explanation=f"{count} transactions on {date_str}. High transaction frequency may need review.",
                reference_transaction_type=None,
            ))

    # 5. Idle stock — last transaction older than 90 days
    if history:
        last_date = _parse_date(history[-1].date)
        idle_days = (datetime.utcnow() - last_date).days
        if idle_days >= 90:
            anomalies.append(AnomalyItem(
                anomaly_type="IDLE",
                severity="LOW",
                score=round(min(1.0, idle_days / 365.0), 3),
                date=history[-1].date[:10],
                explanation=f"No movement for {idle_days} days. Material may be obsolete or under-utilised.",
                reference_transaction_type=None,
            ))

    # Overall risk
    if any(a.severity == "HIGH" for a in anomalies):
        overall = "HIGH_RISK"
    elif any(a.severity == "MEDIUM" for a in anomalies):
        overall = "MEDIUM_RISK"
    elif anomalies:
        overall = "LOW_RISK"
    else:
        overall = "CLEAN"

    note = (
        "⚠️ Advisory: High-risk anomalies detected. Review recent transactions."
        if overall == "HIGH_RISK"
        else "ℹ️ Advisory: No significant anomalies detected for this material."
        if overall == "CLEAN"
        else "ℹ️ Advisory: Minor anomalies detected. No immediate action required."
    )

    return AnomalyResponse(
        material_id=req.material_id,
        material_code=req.material_code,
        unit_abbreviation=req.unit_abbreviation,
        anomaly_count=len(anomalies),
        anomalies=anomalies,
        overall_risk=overall,
        advisory_note=note,
    )


# ─── Request Hint ─────────────────────────────────────────────────────────────

def compute_request_hint(req: RequestHintRequest) -> RequestHintResponse:
    """
    Provide a real-time advisory hint when an employee is about to submit a request.
    NEVER blocks the request — purely informational.
    """
    hint_level = "INFO"
    hint = ""

    if req.request_type.upper() == "OUT":
        available = req.current_stock - req.pending_out_quantity
        if req.requested_quantity > available:
            hint_level = "CAUTION"
            hint = (
                f"⚠️ The requested quantity ({req.requested_quantity} {req.unit_abbreviation}) "
                f"exceeds available stock after pending orders ({available:.2f} {req.unit_abbreviation}). "
                "The gate operator may be unable to fulfil this."
            )
        elif req.current_stock <= req.minimum_stock:
            hint_level = "WARNING"
            hint = (
                f"⚠️ Current stock ({req.current_stock} {req.unit_abbreviation}) is already at or below "
                f"the minimum threshold ({req.minimum_stock} {req.unit_abbreviation}). "
                "Consider reviewing before submitting an OUT request."
            )
        elif req.avg_daily_out_30d is not None and req.avg_daily_out_30d > 0:
            days_after = (req.current_stock - req.requested_quantity) / req.avg_daily_out_30d
            if days_after < 7:
                hint_level = "WARNING"
                hint = (
                    f"⚠️ After this OUT, stock coverage will be ~{days_after:.0f} day(s) "
                    f"based on recent usage. Consider scheduling a reorder."
                )
            else:
                hint = f"ℹ️ Stock coverage after this request: ~{days_after:.0f} days."
        else:
            hint = "ℹ️ Insufficient 30-day consumption history to estimate post-request stock coverage."

    elif req.request_type.upper() == "IN":
        if req.maximum_stock and (req.current_stock + req.requested_quantity) > req.maximum_stock:
            hint_level = "WARNING"
            hint = (
                f"⚠️ This IN quantity would bring stock to "
                f"{req.current_stock + req.requested_quantity} {req.unit_abbreviation}, "
                f"exceeding the maximum ({req.maximum_stock} {req.unit_abbreviation})."
            )
        else:
            hint = f"ℹ️ After this IN, estimated stock: {req.current_stock + req.requested_quantity} {req.unit_abbreviation}."

    return RequestHintResponse(
        material_id=req.material_id,
        hint_level=hint_level,
        hint=hint or "ℹ️ No advisory comment for this request.",
        advisory_note="This hint is advisory only and does not affect request approval.",
    )
