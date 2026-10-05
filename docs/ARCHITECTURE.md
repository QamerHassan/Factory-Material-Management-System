# System Architecture Documentation

## 1. System Overview

The Factory Material Management & Tracking System (**Factory MMS**) is an enterprise industrial platform designed to track material inward and outward flows through an immutable, auditable, multi-role verification pipeline.

```mermaid
graph TD
    User([User / Browser]) <--> |HTTPS / Next.js| Frontend[Frontend: Next.js 16 / React 19]
    Frontend <--> |REST API / JWT Bearer| Backend[Backend: ASP.NET Core 8 Web API]
    Backend <--> |EF Core 8 / Npgsql| Database[(PostgreSQL 15+ Primary Database)]
    Backend <--> |HTTP / X-AI-Service-Key| AIService[AI Service: FastAPI / Python]
```

---

## 2. Invariant Architecture & Core Tenets

The system enforces six core architectural invariants at the database and application levels:

1. **Gate Confirmation Sole Authority**: Only a successful physical confirmation by the Gate Operator updates inventory stock balances (`inventory_stock`). Request submission, checker inspection, and manager approval do NOT touch stock.
2. **Immutable Append-Only Ledger**: The `inventory_transactions` table is append-only. PostgreSQL triggers (`trg_inventory_transactions_immutable`) abort any `UPDATE` or `DELETE` statements at the database engine level.
3. **No Cross-Unit Arithmetic**: Quantities of different units of measure (e.g. KG, PCS, LTR) are never aggregated or converted without explicit conversion rules. Dashboard statistics and reports strictly segment by unit abbreviation.
4. **Backend-Enforced Authorization**: All role restrictions, state machine transitions, and segregation of duties are validated on the backend. Frontend UI states are strictly advisory.
5. **Advisory-Only AI Service**: The Python AI microservice provides demand forecasting, reorder point recommendations, and anomaly detection. It never writes to the database, never alters inventory, and cannot confirm or approve requests. The system operates fully when the AI service is offline.
6. **Segregation of Duties**:
   - Requesters cannot check or approve their own requests.
   - Checkers cannot approve requests they inspected.
   - Approvers cannot confirm requests at the gate.
   - Gate operators cannot confirm their own requests.

---

## 3. Tier Specifications

### 3.1 Frontend (`/frontend`)
- **Framework**: Next.js 16.3.8 (App Router), React 19
- **Styling**: Vanilla Tailwind CSS with high-contrast slate/cyan theme
- **Icons**: Lucide React
- **Network Layer**: Axios instance with automatic JWT header injection and 401 refresh token interceptor
- **Hardware Integrations**: Native HTML5 camera scanner with fallback to manual reference entry for QR gate passes.

### 3.2 Backend API (`/backend`)
- **Framework**: ASP.NET Core 8 Web API, C# 12
- **ORM**: Entity Framework Core 8 with Npgsql provider
- **Security Middleware**:
  - `SecurityHeadersMiddleware`: Enforces CSP, HSTS, X-Frame-Options, X-Content-Type-Options, Referrer-Policy.
  - `GlobalExceptionMiddleware`: Maps exceptions to RFC 7807 Problem Details with unique `X-Correlation-Id`.
  - `RateLimiting`: In-memory sliding window rate limiters for login, export, and QR scan lookup.
  - `CorrelationIdDelegatingHandler`: Outgoing HTTP calls to internal microservices propagate `X-Correlation-Id`.

### 3.3 Database (`PostgreSQL 15+`)
- **Tables**: 26 relational tables (master data, material requests, inspections, approvals, gate passes, inventory ledger, audit trail, notifications).
- **Triggers**:
  - `trg_inventory_transactions_immutable`: Blocks UPDATE and DELETE on `inventory_transactions`.
  - `trg_prevent_stock_negative`: Enforces quantity >= 0 on `inventory_stock`.
- **Concurrency**: Optimistic concurrency via `row_version` on `material_requests` and row-level locking (`SELECT ... FOR UPDATE` ordered by material ID) during gate confirmation.

### 3.4 AI Microservice (`/ai-service`)
- **Framework**: Python 3.11+, FastAPI, Uvicorn
- **Libraries**: scikit-learn, pandas, numpy, pydantic
- **Security**: Bound to `127.0.0.1` (internal network only), authenticated via `X-AI-Service-Key` header with constant-time HMAC comparison.

---

## 4. State Machine Workflow

```
[DRAFT] ──> [SUBMITTED] ──> [UNDER_CHECK] ──> [CHECKED] ──> [UNDER_APPROVAL] ──> [APPROVED / READY_FOR_GATE] ──> [COMPLETED]
   │             │                               │                                     │
   └── [CANCELLED]                               └── [REJECTED_CHECK]                 └── [REJECTED_APPROVAL]
```
