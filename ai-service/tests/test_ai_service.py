import os
from fastapi.testclient import TestClient
from app.main import app

# ── Shared test key (matches env var set in conftest.py) ──────────────────────
_VALID_KEY = os.environ.get("AI_SERVICE_API_KEY", "test-ai-key-secure-random-32-chars-long-2026")
_INVALID_KEY = "wrong-key-totally-invalid"


client = TestClient(app)


def _headers():
    """Return headers with valid internal API key."""
    return {"X-AI-Service-Key": _VALID_KEY}


def _assert_key_not_in_response(data):
    """Assert the API key is never echoed in the response body."""
    assert _VALID_KEY not in str(data), "API key must not appear in response body"


# ── Health (no key required) ──────────────────────────────────────────────────

def test_health_check():
    """Health endpoint is exempt from API-key middleware."""
    response = client.get("/health")
    assert response.status_code == 200
    data = response.json()
    assert data["status"] == "healthy"


# ── Security: missing / invalid key -> 401 ───────────────────────────────────

def test_missing_key_returns_401():
    """Requests without X-AI-Service-Key header must return 401."""
    response = client.get("/ai/status")
    assert response.status_code == 401
    body = response.json()
    assert "detail" in body
    assert _VALID_KEY not in str(body)


def test_invalid_key_returns_401():
    """Requests with wrong X-AI-Service-Key must return 401."""
    response = client.get("/ai/status", headers={"X-AI-Service-Key": _INVALID_KEY})
    assert response.status_code == 401
    body = response.json()
    assert "detail" in body
    assert _VALID_KEY not in str(body)


def test_key_not_echoed_in_status_response():
    """The API key must not appear in any response body."""
    response = client.get("/ai/status", headers=_headers())
    assert response.status_code == 200
    _assert_key_not_in_response(response.json())


# ── Status endpoint ───────────────────────────────────────────────────────────

def test_ai_status():
    response = client.get("/ai/status", headers=_headers())
    assert response.status_code == 200
    data = response.json()
    assert data["status"] == "healthy"
    assert "forecast" in data["capabilities"]
    assert "reorder-suggestions" in data["capabilities"]
    assert "anomalies" in data["capabilities"]
    assert "request-hint" in data["capabilities"]


# ── Advisory endpoint coverage ───────────────────────────────────────────────

def test_all_ai_endpoints_return_advisory_responses_successfully():
    """
    Verify that all four advisory endpoints (forecast, reorder-suggestions,
    anomalies, request-hint) return 200 OK with advisory disclaimers.
    """
    # Forecast
    r = client.post("/ai/forecast", headers=_headers(), json={
        "material_id": "snap-mat", "material_code": "SNAP-001", "unit_abbreviation": "KG",
        "current_stock": 200.0, "minimum_stock": 10.0, "forecast_days": 7,
        "history": [{"date": "2026-01-01T00:00:00Z", "transaction_type": "OUT",
                     "quantity": 5.0, "quantity_after": 195.0}],
    })
    assert r.status_code == 200
    assert "advisory" in str(r.json()).lower()

    # Reorder suggestions
    r = client.post("/ai/reorder-suggestions", headers=_headers(), json={
        "materials": [{"material_id": "snap-mat", "material_code": "SNAP-001",
                       "material_name": "Snapshot Material", "unit_abbreviation": "KG",
                       "current_stock": 5.0, "minimum_stock": 20.0, "maximum_stock": 100.0,
                       "avg_daily_out_30d": 1.0, "stock_status": "LOW"}]
    })
    assert r.status_code == 200

    # Anomalies
    r = client.post("/ai/anomalies", headers=_headers(), json={
        "material_id": "snap-mat", "material_code": "SNAP-001",
        "material_name": "Snapshot Material", "unit_abbreviation": "KG",
        "history": [{"date": "2026-01-01T00:00:00Z", "transaction_type": "OUT",
                     "quantity": 5.0, "quantity_after": 195.0}],
    })
    assert r.status_code == 200

    # Request hint
    r = client.post("/ai/request-hint", headers=_headers(), json={
        "material_id": "snap-mat", "material_code": "SNAP-001",
        "material_name": "Snapshot Material", "unit_abbreviation": "KG",
        "request_type": "OUT", "requested_quantity": 3.0,
        "current_stock": 50.0, "minimum_stock": 10.0, "maximum_stock": 100.0,
        "avg_daily_out_30d": 1.0, "pending_in_quantity": 0.0, "pending_out_quantity": 0.0,
    })
    assert r.status_code == 200


# ── Forecast ──────────────────────────────────────────────────────────────────

def test_forecast_success():
    payload = {
        "material_id": "mat-123",
        "material_code": "RM-STL-001",
        "unit_abbreviation": "KG",
        "current_stock": 100.0,
        "minimum_stock": 20.0,
        "forecast_days": 14,
        "history": [
            {"date": "2026-03-01T10:00:00Z", "transaction_type": "OUT", "quantity": 10.0, "quantity_after": 90.0},
            {"date": "2026-03-02T10:00:00Z", "transaction_type": "OUT", "quantity": 15.0, "quantity_after": 75.0},
            {"date": "2026-03-03T10:00:00Z", "transaction_type": "IN",  "quantity": 50.0, "quantity_after": 125.0},
        ],
    }
    response = client.post("/ai/forecast", json=payload, headers=_headers())
    assert response.status_code == 200
    data = response.json()
    assert data["material_id"] == "mat-123"
    assert len(data["points"]) == 14
    assert "advisory_note" in data
    assert "advisory" in data["advisory_note"].lower()
    _assert_key_not_in_response(data)


def test_forecast_empty_history_validation():
    payload = {
        "material_id": "mat-123",
        "material_code": "RM-STL-001",
        "unit_abbreviation": "KG",
        "current_stock": 100.0,
        "minimum_stock": 20.0,
        "forecast_days": 14,
        "history": [],
    }
    response = client.post("/ai/forecast", json=payload, headers=_headers())
    assert response.status_code == 422


# ── Reorder suggestions ───────────────────────────────────────────────────────

def test_reorder_suggestions_success():
    payload = {
        "materials": [
            {
                "material_id": "mat-low",
                "material_code": "RM-LOW-001",
                "material_name": "Low Stock Material",
                "unit_abbreviation": "L",
                "current_stock": 5.0,
                "minimum_stock": 20.0,
                "maximum_stock": 100.0,
                "avg_daily_out_30d": 2.0,
                "stock_status": "LOW",
            },
            {
                "material_id": "mat-ok",
                "material_code": "RM-OK-001",
                "material_name": "Adequate Material",
                "unit_abbreviation": "KG",
                "current_stock": 80.0,
                "minimum_stock": 20.0,
                "maximum_stock": 100.0,
                "avg_daily_out_30d": 1.0,
                "stock_status": "NORMAL",
            },
        ]
    }
    response = client.post("/ai/reorder-suggestions", json=payload, headers=_headers())
    assert response.status_code == 200
    data = response.json()
    assert "suggestions" in data
    assert any(s["material_code"] == "RM-LOW-001" for s in data["suggestions"])
    assert "advisory" in data["advisory_note"].lower()
    _assert_key_not_in_response(data)


def test_reorder_suggestions_empty_payload():
    response = client.post("/ai/reorder-suggestions", json={"materials": []}, headers=_headers())
    assert response.status_code == 422


# ── Anomaly detection ─────────────────────────────────────────────────────────

def test_anomalies_detection():
    payload = {
        "material_id": "mat-456",
        "material_code": "RM-ANOM-001",
        "material_name": "Anomaly Material",
        "unit_abbreviation": "PCS",
        "history": [
            {"date": "2026-03-01T10:00:00Z", "transaction_type": "OUT", "quantity": 5.0,   "quantity_after": 95.0},
            {"date": "2026-03-02T10:00:00Z", "transaction_type": "OUT", "quantity": 500.0, "quantity_after": 45.0},
        ],
    }
    response = client.post("/ai/anomalies", json=payload, headers=_headers())
    assert response.status_code == 200
    data = response.json()
    assert "overall_risk" in data
    assert data["overall_risk"] in ["CLEAN", "LOW_RISK", "MEDIUM_RISK", "HIGH_RISK"]
    assert "advisory_note" in data
    _assert_key_not_in_response(data)


# ── Request hint ──────────────────────────────────────────────────────────────

def test_request_hint_out_exceeds_stock():
    payload = {
        "material_id": "mat-789",
        "material_code": "RM-HINT-001",
        "material_name": "Hint Material",
        "unit_abbreviation": "KG",
        "request_type": "OUT",
        "requested_quantity": 80.0,
        "current_stock": 50.0,
        "minimum_stock": 10.0,
        "maximum_stock": 100.0,
        "avg_daily_out_30d": 5.0,
        "pending_in_quantity": 0.0,
        "pending_out_quantity": 10.0,
    }
    response = client.post("/ai/request-hint", json=payload, headers=_headers())
    assert response.status_code == 200
    data = response.json()
    assert data["hint_level"] == "CAUTION"
    assert "exceeds available stock" in data["hint"]
    _assert_key_not_in_response(data)


def test_request_hint_missing_avg_daily_out_safe():
    payload = {
        "material_id": "mat-789",
        "material_code": "RM-HINT-001",
        "material_name": "Hint Material",
        "unit_abbreviation": "KG",
        "request_type": "OUT",
        "requested_quantity": 5.0,
        "current_stock": 50.0,
        "minimum_stock": 10.0,
        "maximum_stock": 100.0,
        "pending_in_quantity": 0.0,
        "pending_out_quantity": 0.0,
    }
    response = client.post("/ai/request-hint", json=payload, headers=_headers())
    assert response.status_code == 200
    data = response.json()
    assert "Insufficient 30-day consumption history" in data["hint"]
    _assert_key_not_in_response(data)
