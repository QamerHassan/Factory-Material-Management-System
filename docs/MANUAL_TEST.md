# MANUAL_TEST.md — Phase 10.5 Manual Verification Checklist

> **Scope:** UI/UX enhancements only. Business logic, stock transitions, and approval rules are unchanged.

---

## Prerequisites

```powershell
# Backend
$env:DB_PASSWORD = "<YOUR_DB_PASSWORD>"
$env:JWT_SECRET  = "super_secret_jwt_key_factory_material_tracking_system_2026_secure!"
cd backend\src\FactoryMms.Api && dotnet run --environment Development

# AI service (optional — dashboards degrade gracefully without it)
$env:AI_SERVICE_API_KEY = "test_ai_key_secure_random_32_chars_2026"
cd ai-service && python -m uvicorn app.main:app --host 127.0.0.1 --port 8000

# Frontend
cd frontend && npm run dev
```

---

## MT-01 — Dark / Light / System Theme Toggle

| # | Step | Expected |
|---|------|----------|
| 1 | Open `http://localhost:3000/login` | Page loads in **dark** mode |
| 2 | Log in as any user | Dashboard still dark |
| 3 | Click 🌙 button (top-right header) | Switches to **light** mode |
| 4 | Reload (F5) | Light mode **persists** — no flash |
| 5 | Click toggle again | **System** mode |
| 6 | Click again | Back to **Dark** |
| 7 | DevTools → Local Storage | Key `fmms-theme` = current selection |

---

## MT-02 — Admin Dashboard Charts

Login: `Admin` / `5121472`

| # | Chart | Check |
|---|-------|-------|
| 1 | Requests by Status (donut) | Click slice → `/admin/requests?status=…` |
| 2 | 7-Day Movement Volume (line) | Shows IN/OUT **counts** (not quantities). Tooltip shows exact count |
| 3 | Stock Status Distribution (donut) | Click "Low" → `/admin/inventory?status=LOW` |
| 4 | Workflow Bottlenecks (bar) | 5 stages shown |
| 5 | Top 10 Materials (horizontal bar) | Shows movement count; label = `Material (unit)` |
| 6 | All 6 KPI cards | Each links to correct filtered page |
| 7 | Switch to Light mode | Charts recolor correctly (no hardcoded dark colors) |

**Rule:** No chart shows cross-unit totals. Top Materials labels always include unit suffix.

---

## MT-03 — Manager Dashboard Charts

Login: `Manager` / `Manager123!`

| # | Chart | Check |
|---|-------|-------|
| 1 | Approval Breakdown (donut) | Pending→`/manager/pending`; Approved→`/manager/history?action=APPROVED` |
| 2 | 7-Day Movement (line) | Factory-wide IN/OUT counts |
| 3 | Stock Alerts (bar) | Only visible if any alert count > 0 |

---

## MT-04 — Checker Dashboard Charts

Login: `Checker` / `Checker123!`

| # | Chart | Check |
|---|-------|-------|
| 1 | Today's Results (donut) | Accepted/Rejected/Pending. Click→history or pending |
| 2 | Inspection Counts — Today (bar) | 3 bars with real data |

---

## MT-05 — Employee Dashboard Chart

Login: `Employee` / `Employee123!`

| # | Chart | Check |
|---|-------|-------|
| 1 | My Requests by Status (donut) | Click Draft → `/employee/requests?status=DRAFT` |
| 2 | 6 KPI cards | All are clickable links |

---

## MT-06 — Gate Dashboard Charts

Login: `gate` / `Gate123!`

| # | Chart | Check |
|---|-------|-------|
| 1 | Today's Gate Activity (donut) | IN vs OUT confirmations |
| 2 | Ready Queue vs Avg Time (bar) | Queue count and avg minutes |
| 3 | Empty state | If no data: empty state shown (not crash) |
| 4 | Workflow tabs | Still function independently |

---

## MT-07 — Navigation Link Audit

For each role, every sidebar link opens a real page (not 404, not login redirect).

### Admin (15 links)
- [ ] `/admin` Dashboard
- [ ] `/admin/reports` Reports & Analytics
- [ ] `/admin/ai` AI Insights
- [ ] `/admin/inventory` Inventory & Stock
- [ ] `/admin/inventory/ledger` Global Ledger
- [ ] `/admin/inventory/reconcile` Reconciliation
- [ ] `/admin/materials` Materials
- [ ] `/admin/categories` Categories
- [ ] `/admin/units` Units of Measure
- [ ] `/admin/suppliers` Suppliers
- [ ] `/admin/vehicles` Vehicles
- [ ] `/admin/drivers` Drivers
- [ ] `/admin/requests` All Requests
- [ ] `/admin/audit` Audit & Transactions
- [ ] `/admin/notifications` Notifications

### Employee (6 links)
- [ ] `/employee` Dashboard
- [ ] `/employee/stock` Stock Catalog
- [ ] `/employee/requests/new?type=IN` New IN Request
- [ ] `/employee/requests/new?type=OUT` New OUT Request
- [ ] `/employee/requests` My Requests
- [ ] `/employee/notifications` Notifications

### Checker (5 links)
- [ ] `/checker` Dashboard
- [ ] `/checker/stock` Stock Levels
- [ ] `/checker/pending` Pending Checks
- [ ] `/checker/history` My Inspections
- [ ] `/checker/notifications` Notifications

### Manager (9 links)
- [ ] `/manager` Dashboard
- [ ] `/manager/reports` Reports & Analytics
- [ ] `/admin/ai` AI Insights
- [ ] `/manager/inventory` Inventory & Stock
- [ ] `/manager/inventory/ledger` Global Ledger
- [ ] `/manager/pending` Pending Approvals
- [ ] `/manager/history` Approval History
- [ ] `/manager/requests` All Requests
- [ ] `/manager/notifications` Notifications

### Gate (5 links) — `/gate/notifications` new in Phase 10.5
- [ ] `/gate` Gate Dashboard
- [ ] `/gate/stock` Stock Levels
- [ ] `/gate/scan` Scan QR Code
- [ ] `/gate/lookup` Manual Verification
- [ ] `/gate/notifications` Notifications ← **new**

**Check:** Notification bell in header always links to role page, never `href="#"`.

---

## MT-08 — QR Pass Print (Dark-on-White in Any Theme)

1. Switch to Light mode
2. Complete a gate confirmation → print QR pass
3. **Expected:** Print preview = dark text on white background
4. Switch to Dark mode, repeat
5. **Expected:** Same — always dark-on-white

---

## MT-09 — Custom 404 Page

1. Navigate to `http://localhost:3000/this-does-not-exist`
2. **Expected:** Gradient "404", "Page Not Found", Go Home + Go Back buttons work

---

## MT-10 — Chart Loading and Error States

1. Stop backend, navigate to any dashboard
2. **Expected:** Animated loading skeleton (not crash)
3. After timeout: "Could not load" error + "Try again" button
4. Restart backend, click "Try again"
5. **Expected:** Charts load successfully

---

## MT-11 — Responsive Layout

| Width | Expected |
|-------|---------|
| 375px | Hamburger, charts full-width, 2-col KPI |
| 768px | 2-col KPI, no sidebar |
| 1280px | Sidebar + 3-col KPI, charts side by side |

---

## MT-12 — AI Service Graceful Degradation

1. Stop AI service
2. Navigate to `/admin/ai` — AI page shows error state, no crash
3. Navigate to `/admin` — main dashboard loads normally

---

## Automated Test Summary

| Suite | Command | Expected |
|-------|---------|----------|
| .NET backend | `dotnet test backend/tests/…` | 597/597 passed (591 + 6 new) |
| Python AI | `cd ai-service && pytest -v` | 13/13 passed |
| Next.js build | `cd frontend && npm run build` | 0 errors, 51 pages |
| Playwright nav-crawler | `npx playwright test e2e/nav-crawler.spec.ts` | All pass |

---

*Phase 10.5 — Dashboard Charts, Navigation, Dark/Light Mode*
