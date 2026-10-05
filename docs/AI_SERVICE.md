# AI Service Documentation & Architecture Guide

## 1. Overview

The **Factory Material AI Service** is an advisory Python/FastAPI microservice integrated into the Factory Material Management & Tracking System. It provides real-time demand forecasting, transaction anomaly detection, automated reorder suggestions, and submission hints.

### Core Architecture & Guarantees
- **Advisory Only**: The AI service provides insights and warnings. It **NEVER** writes directly to the database, never modifies `inventory_stock` or `inventory_transactions`, and never approves or rejects any business requests.
- **Architectural Isolation**: The browser client **NEVER** communicates with the FastAPI service directly. All client requests flow through the .NET Web API (`/api/v1/ai/*`), which enforces authentication, authorization, role checks, and database lookups before querying the internal AI service.
- **Zero Workflow Disruption (Graceful Fallback)**: If the AI service is offline or times out, the .NET backend catches the exception and returns a structured advisory fallback notice (e.g. `[ADVISORY] AI service is currently unavailable`). The core transactional workflow (request creation, inspection, approval, gate confirmation) continues uninterrupted.
- **Strict Unit Isolation**: In accordance with system-wide inventory integrity rules, consumption metrics and reorder suggestions are computed strictly per material in the material's specific unit of measure. Cross-unit quantity sums are strictly prohibited.
- **Local Network Exposure**: In production and development, the service is bound strictly to `127.0.0.1:8000` (or an internal Docker network), never exposing open ports to the external internet.

---

## 2. API Endpoints

### Internal FastAPI Endpoints (Port 8000)

| Endpoint | Method | Input | Description |
|---|---|---|---|
| `/health` | `GET` | None | Liveness and health probe. |
| `/ai/status` | `GET` | None | Reports service capabilities and operational status. |
| `/ai/forecast` | `POST` | `ForecastRequest` | 7–365 day statistical demand forecast per material. |
| `/ai/reorder-suggestions` | `POST` | `ReorderSuggestionsRequest` | Evaluates active materials for reorder priority (LOW, OUT_OF_STOCK, <30d coverage). |
| `/ai/anomalies` | `POST` | `AnomalyCheckRequest` | Detects transaction spikes, unusual frequency, and idle stock (>90 days). |
| `/ai/request-hint` | `POST` | `RequestHintRequest` | Pre-submission advisory hint based on current stock, pending movements, and 30-day usage. |

### .NET Gateway Endpoints (`/api/v1/ai`)

| Gateway Endpoint | Method | Allowed Roles | Description |
|---|---|---|---|
| `/api/v1/ai/status` | `GET` | `ADMIN`, `MANAGER` | Health and connectivity check. |
| `/api/v1/ai/forecast/{materialId}` | `GET` | `ADMIN`, `MANAGER` | Historical transaction aggregation and demand projection. |
| `/api/v1/ai/reorder-suggestions` | `GET` | `ADMIN`, `MANAGER` | Automated reorder suggestions for active inventory. |
| `/api/v1/ai/anomalies/{materialId}` | `GET` | `ADMIN`, `MANAGER` | Single-material transaction anomaly audit. |
| `/api/v1/ai/anomalies` | `GET` | `ADMIN`, `MANAGER` | Batch anomaly audit across all active inventory materials. |
| `/api/v1/ai/request-hint` | `POST` | `EMPLOYEE`, `CHECKER`, `MANAGER`, `ADMIN` | Contextual hint before request submission. |

---

## 3. Security & Access Control Matrix

| Role | Status | Forecast | Reorder Suggestions | Anomalies | Request Hint |
|---|---|---|---|---|---|
| **Admin** | Allowed (200) | Allowed (200) | Allowed (200) | Allowed (200) | Allowed (200) |
| **Manager** | Allowed (200) | Allowed (200) | Allowed (200) | Allowed (200) | Allowed (200) |
| **Checker** | Forbidden (403) | Forbidden (403) | Forbidden (403) | Forbidden (403) | Allowed (200) |
| **Employee** | Forbidden (403) | Forbidden (403) | Forbidden (403) | Forbidden (403) | Allowed (200) |
| **Gate Operator** | Forbidden (403) | Forbidden (403) | Forbidden (403) | Forbidden (403) | Forbidden (403) |
| **Unauthenticated**| Unauthorized (401) | Unauthorized (401) | Unauthorized (401) | Unauthorized (401) | Unauthorized (401) |

---

## 4. Running the Service Locally

### Prerequisites
- Python 3.11+
- Virtual environment (`ai-service/venv`)

### Installation & Execution
```bash
# Navigate to ai-service directory
cd ai-service

# Install pinned dependencies
pip install -r requirements.txt

# Run pytest unit test suite
pytest -q

# Start AI service binding strictly to localhost
python -m uvicorn app.main:app --host 127.0.0.1 --port 8000
```
