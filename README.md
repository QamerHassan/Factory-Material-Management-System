# Factory Material Management & Tracking System (Factory MMS)

A production-ready Factory Material Management & Tracking System built with Next.js, .NET 8 Web API, EF Core, PostgreSQL, and Python FastAPI.

---

## Architecture & Technology Stack

- **Frontend**: Next.js 16 (App Router), React 19, TypeScript, Tailwind CSS, Axios, Lucide Icons
- **Backend**: .NET 8 Web API, Entity Framework Core 8, JWT Authentication, BCrypt.Net, Serilog, FluentValidation
- **Database**: PostgreSQL (21 core business tables + `refresh_tokens` + baseline migrations)
- **AI Microservice**: Python FastAPI (Forecasting, anomaly detection, OCR placeholder)

---

## Phase Status

- [x] **Phase 1: Project Setup + Auth + Roles** (Completed & Verified)
  - Backend Clean Architecture (Domain, Application, Infrastructure, API, Tests)
  - Database Baseline Migrations & Idempotent Seeder (Permissions, Roles, Demo Users)
  - JWT Bearer Authentication & Refresh Token Rotation with SHA-256
  - 20 Integration Tests passing (100% pass rate)
  - Next.js Frontend with dark industrial design, responsive AppShell, role-based navigation, Axios interceptors
  - Docker Compose configuration for multi-service deployment
- [x] **Phase 2: Swagger UI + Master Data Management** (Completed & Verified)
  - Swagger UI OpenAPI documentation with JWT Bearer scheme (`/swagger`, `/swagger/v1/swagger.json`)
  - Full CRUD & lookup endpoints for Categories, Units, Materials, Suppliers, Vehicles, and Drivers
  - Business rules: Case-insensitive unique constraints (409), deactivation without hard delete, referential unit change safety
  - Zero-stock `inventory_stock` initialization on material creation
  - Automated JSONB audit logging for all mutations with before/after snapshots
  - Frontend Admin Master Data management suite with responsive `DataTable`, `FormModal`, `ConfirmDialog`, `StatusBadge`, `SearchableSelect`, and cached `useLookups` hook
  - 29 Integration Tests passing (100% pass rate)
- [x] **Phase 3: Material Request Workflow (Employee / Requester)** (Completed & Verified)
  - Full State Machine implementation (11 statuses) with atomic transitions and concurrency guards
  - Request numbering: `REQ-IN-000001` and `REQ-OUT-000001` (6-digit zero-padded, separate atomic counters)
  - Create / Edit / Submit / Cancel workflow for IN (supplier required) and OUT (destination required)
  - Zero stock impact on submit (stock adjustments reserved strictly for Phase 6 gate confirmation)
  - Full status history tracking (`request_status_history`) and structured audit logs
  - Checker notification dispatch on submission
  - In-app Notification center (`GET/POST /api/v1/notifications`) with polling badge in AppShell
  - Employee portal: Quick-action Dashboard, New Request form (multi-item with stock warnings), My Requests list with filtering, Request Detail with vertical Status Timeline
  - Manager & Admin request portals with full filterable view and Admin cancellation capability
  - 49 Integration Tests passing (100% pass rate: 29 Phase 1+2 + 20 Phase 3)
- [x] **Phase 4: Physical Check (Checker / Inspector Workflow)** (Completed & Verified)
  - Physical inspection workflow: `GET /checks/pending`, `GET /checks/{id}`, `POST /checks/{id}`, `GET /checks/history`, `GET /checks/summary`
  - Business rules: segregation of duties (checker ≠ requester), exact item set validation, actual ≤ requested (config override), variance remarks threshold, OUT stock warning non-blocking
  - State machine: `PENDING_CHECK → CHECKED → PENDING_APPROVAL` (accept); `PENDING_CHECK → REJECTED_CHECK` (reject)
  - Checker portal: pending queue with auto-refresh (30s), item match/fill buttons, confirmation dialog, sticky action bar, success screen with next-pending button
  - Inspection results exposed in all detail pages (Employee, Manager, Admin)
  - 62 Integration Tests passing (13 new Phase 4 tests)
- [x] **Phase 5: Manager Approval Workflow** (Completed & Verified)
  - Approval workflow: `GET /approvals/pending`, `GET /approvals/{id}`, `POST /approvals/{id}/decide`, `GET /approvals/history`, `GET /approvals/summary`
  - Business rules: segregation of duties (approver ≠ requester ≠ inspector), `REJECTED` requires remarks (min 5 chars), variance flag, OUT stock non-blocking warning
  - State machine: `PENDING_APPROVAL → APPROVED → READY_FOR_GATE` (approve); `PENDING_APPROVAL → REJECTED_APPROVAL` (reject)
  - Notifications: requester + all active GATE_OPERATOR users on approval; requester only on rejection
  - Manager portal: dashboard with metrics, pending queue (cards/table, auto-refresh, variance tags, wait-time badges), approval screen with sticky bar, approval history
  - Approval decision exposed in Employee, Manager, and Admin request detail pages
  - 77 Integration Tests passing (15 new Phase 5 tests)
- [x] **Phase 6: Gate Operations, QR Verification & Inventory Ledger** (Completed & Verified)
  - QR Code generation (`GET /api/v1/requests/{id}/qr`) and live camera/manual scanning (`GET /api/v1/gate/lookup/{requestNo}`)
  - Atomic confirmation (`POST /api/v1/gate/confirm`): the sole mechanism that updates stock balances
  - Immutable transactions ledger (`inventory_transactions`) protected by PostgreSQL triggers
  - Deadlock-free row locking (`SELECT ... FOR UPDATE`) ordered by material_id
  - Segregation of duties: operator cannot confirm their own request
  - Concurrency token protection via `rowVersion` (409 on conflict)
  - Gate Operations Portal (`/gate`): KPI cards, HTML5 video camera QR scanner, Ready Queue, Transaction History
  - Printable QR Gate Pass integrated into Employee Request Detail
  - 93 Integration Tests passing (14 new Phase 6 tests)
- [x] **Phase 7: Inventory (Stock Views, Ledger, Reconciliation)** (Completed & Verified)
  - Real-time stock list, material stock detail, running balance calculation
  - Ledger statement queries with seq-ordered audit trail
  - Inventory reconciliation command with automated variance detection
  - 109 Integration Tests passing
- [x] **Phase 8: Notifications, Audit Trail & Reporting** (Completed & Verified)
  - Real-time in-app notification center (polling, unread counts, mark-all-as-read)
  - Full audit log querying with sensitive key redaction (passwords, tokens, keys)
  - Movement, stock summary, and transaction reports with streaming CSV export
  - CSV injection protection against Excel formula execution (`=`, `+`, `-`, `@`, tab, CR)
  - 124 Integration Tests passing
- [x] **Phase 9: AI Microservice Integration** (Completed & Verified)
  - Python FastAPI microservice with demand forecasting, reorder suggestions, anomaly detection
  - Internal network isolation (`127.0.0.1`), authenticated via `X-AI-Service-Key`
  - Advisory-only architecture: system remains 100% operational when AI is offline
  - 13 Python pytest tests passing; 139 .NET backend tests passing
- [x] **Phase 10: Production Readiness, Hardening & E2E Testing** (Completed & Verified)
  - Security hardening: CSRF/CSP headers, brute force login rate limiter, token revocation blacklist
  - IDOR object-level authorization & Segregation of Duties matrix verification
  - Performance: Database index migrations, stream-based exports, paginated lists
  - Frontend E2E: 31 Playwright tests passing covering login, IN/OUT chain, gate lookup, CSV downloads
  - Disaster recovery: Automated PostgreSQL backup/restore script (`scripts/backup_restore.py`) with zero-discrepancy drill verification
  - 190 .NET backend tests passing; 13 Python tests passing; 31 Playwright E2E tests passing

---

## Demo Test Credentials

| Role | Username | Password | Default Portal Route |
| :--- | :--- | :--- | :--- |
| **Admin** | `Admin` | `5121472` | `/admin` |
| **Employee** | `employee` | `Employee123!` | `/employee` |
| **Checker** | `checker` | `Checker123!` | `/checker` |
| **Manager** | `manager` | `Manager123!` | `/manager` |
| **Gate Operator** | `gate` | `Gate123!` | `/gate` |

---

## Local Development Setup

### 1. Backend (.NET 8 Web API)

Ensure PostgreSQL is running locally on port 5432, then:

```bash
cd backend
dotnet run --project src/FactoryMms.Api
```
- Health checks: `http://localhost:5000/health` (DB check) and `http://localhost:5000/health/db`
- Swagger UI (Development only): `http://localhost:5000/swagger`

To run backend tests:
```bash
cd backend
dotnet test --filter "Category!=Load"
```

### 2. AI Microservice (Python FastAPI)

```bash
cd ai-service
pip install -r requirements.txt
python -m uvicorn app.main:app --host 127.0.0.1 --port 8000
```

To run AI service tests:
```bash
cd ai-service
pytest -q
```

### 3. Frontend (Next.js)

```bash
cd frontend
npm.cmd install
npm.cmd run dev
```

To run Playwright End-to-End tests:
```bash
cd frontend
npx playwright test
```

### 4. Disaster Recovery & Invariant Verification Drill

```bash
python scripts/backup_restore.py drill
```

### 2. Frontend (Next.js)

```bash
cd frontend
# On Windows PowerShell, use npm.cmd
npm.cmd install
npm.cmd run dev
```
- Web Application: `http://localhost:3000`
- Login Page: `http://localhost:3000/login`

### 3. Docker Compose

```bash
docker-compose up --build
```
*(Connects to host PostgreSQL instance on `localhost:5432` / `host.docker.internal`)*

---

## Mobile Camera QR Scanning Guide (HTTPS / LAN)

Modern mobile browsers (Chrome, Safari, Edge) require a **Secure Context (HTTPS or localhost)** to grant camera permissions (`navigator.mediaDevices.getUserMedia`). When testing the Gate QR Scanner on a physical smartphone over local Wi-Fi:

### Option A: Next.js Built-in Experimental HTTPS (Recommended)
1. Start Next.js with the experimental HTTPS flag:
   ```bash
   cd frontend
   npm run dev -- --experimental-https
   ```
2. Next.js generates a self-signed certificate. Open the displayed URL (`https://<your-lan-ip>:3000`) on your mobile browser.
3. Accept the self-signed certificate warning in your phone's browser, then navigate to `/gate/lookup` and tap **"Start Camera"**.

### Option B: Local Port Forwarding via ADB (Android USB)
1. Connect your Android device via USB and enable USB Debugging.
2. In Google Chrome desktop, visit `chrome://inspect/#devices`.
3. Configure Port Forwarding: Port `3000` -> `localhost:3000`.
4. Open `http://localhost:3000` in Chrome on your phone. Chrome treats `localhost` as a secure context, enabling camera access immediately without SSL certificates!

### Option C: Cloudflare Tunnel or ngrok
1. Run `ngrok http 3000` or `cloudflared tunnel --url http://localhost:3000`.
2. Open the provided HTTPS forwarding URL directly on any mobile device.

---

## End-to-End Manual Workflow Walkthrough

Experience the full 5-stage material tracking lifecycle from requisition to inventory update:

1. **Requisition (Employee)**
   - Login as `employee` / `Employee123!` at `/login`.
   - Go to `/employee/requests/new`.
   - Select Request Type `IN` (Inbound Goods Receipt) or `OUT` (Outbound Dispatch).
   - Add items, select materials, enter quantities, and click **Submit Request**.
   - Status transitions to `PENDING_CHECK`.

2. **Physical Inspection (Checker)**
   - Login as `checker` / `Checker123!`.
   - Access the Pending Checks queue at `/checker/pending`.
   - Open the request, count items, enter `Actual Quantity` (or use "Match All").
   - Click **Accept Inspection**. Status transitions to `PENDING_APPROVAL`.

3. **Management Approval (Manager)**
   - Login as `manager` / `Manager123!`.
   - Access `/manager/approvals`.
   - Review request, variance flags, and requester details.
   - Click **Approve**. Status transitions to `READY_FOR_GATE`. A secure QR code is automatically generated!

4. **Gate Verification & Physical Stock Confirmation (Gate Operator)**
   - Login as `gate` / `Gate123!`.
   - Navigate to `/gate/lookup`.
   - Scan the QR pass using camera, or enter the Request Number manually (e.g., `REQ-IN-000001`).
   - Confirm individual item quantities received/dispatched at the physical gate.
   - Click **Confirm Gate Movement**. Status transitions to `COMPLETED`.
   - **PostgreSQL atomic trigger & ledger update executes**: appends to `inventory_transactions` and updates `inventory_stock`.

5. **Inventory & Ledger Verification (Admin / Manager)**
   - Login as `Admin` / `5121472`.
   - Navigate to `/admin/inventory`.
   - Verify stock balances, real-time KPI cards, and movement history.
   - Run **Reconciliation** (`/admin/inventory/reconcile`) to verify 100% cryptographic ledger continuity with 0 chain breaks!
