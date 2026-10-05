# Factory Material Management System — API Documentation

## Swagger UI & OpenAPI Specification

- **Swagger UI Interactive Portal**: [http://localhost:5000/swagger](http://localhost:5000/swagger)
- **Raw OpenAPI Spec (JSON)**: [http://localhost:5000/swagger/v1/swagger.json](http://localhost:5000/swagger/v1/swagger.json)
- **Development Redirect**: `GET http://localhost:5000/` automatically redirects to `/swagger`.
- **JWT Authorization**: Use the green **Authorize** button in Swagger UI to authenticate with Bearer tokens (`Bearer <accessToken>`).

---

## Standard Response & Error Format

### Success Response (`200 OK`, `201 Created`)
```json
{
  "success": true,
  "message": "Operation successful.",
  "data": { ... },
  "errors": null
}
```

### Error Response (`400`, `401`, `403`, `404`, `409`, `500`)
```json
{
  "code": "CONFLICT",
  "message": "A category with name 'Raw Material' already exists.",
  "details": null
}
```

### Standard Pagination Response
```json
{
  "success": true,
  "data": {
    "items": [ ... ],
    "page": 1,
    "pageSize": 10,
    "totalCount": 42,
    "totalPages": 5
  }
}
```

---

## 1. Authentication Endpoints (`/api/v1/auth`)

| Method | Endpoint | Auth | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/v1/auth/login` | Anonymous | Authenticates with `usernameOrEmail` and `password`. Returns JWT and Refresh Token. |
| `POST` | `/api/v1/auth/refresh` | Anonymous | Rotates refresh token and issues a new access token. |
| `POST` | `/api/v1/auth/logout` | Authenticated | Revokes refresh token and terminates session. |
| `GET` | `/api/v1/auth/me` | Authenticated | Retrieves current user profile, assigned roles, and granted permissions. |

---

## 2. Master Data Endpoints (`/api/v1`)

### Material Categories (`/api/v1/categories`)
- `GET /api/v1/categories` — Paginated list with `search`, `sortBy`, `sortDescending`, `isActive` filters. *(All authenticated roles)*
- `GET /api/v1/categories/{id}` — Single category by ID. *(All authenticated roles)*
- `POST /api/v1/categories` — Create category with unique name. *(Requires `master.manage` / Admin)*
- `PUT /api/v1/categories/{id}` — Update category name and description. *(Requires `master.manage` / Admin)*
- `PATCH /api/v1/categories/{id}/status` — Activate/deactivate category (`{ "isActive": boolean }`). *(Requires `master.manage` / Admin)*

### Units of Measure (`/api/v1/units`)
- `GET /api/v1/units` — Paginated list of measurement units (KG, PCS, LTR, MTR, BOX). *(All authenticated roles)*
- `GET /api/v1/units/{id}` — Single unit by ID. *(All authenticated roles)*
- `POST /api/v1/units` — Create unit with unique name and abbreviation. *(Requires `master.manage` / Admin)*
- `PUT /api/v1/units/{id}` — Update unit name and abbreviation. *(Requires `master.manage` / Admin)*
*(Units have no hard delete or deactivation)*

### Materials Catalog (`/api/v1/materials`)
- `GET /api/v1/materials` — Paginated list supporting `search`, `categoryId`, `lowStock=true`, `isActive`, `sortBy`. Includes category name, unit, min/max stock, and current stock. *(All authenticated roles)*
- `GET /api/v1/materials/{id}` — Single material with inventory stock levels. *(All authenticated roles)*
- `POST /api/v1/materials` — Create material. **Automatically initializes an `inventory_stock` row with 0 quantity** in the same transaction. Requires active category and valid unit. *(Requires `master.manage` / Admin)*
- `PUT /api/v1/materials/{id}` — Update material. **Referential safety:** Unit change is blocked (409) if any inventory transactions or requests reference this material. *(Requires `master.manage` / Admin)*
- `PATCH /api/v1/materials/{id}/status` — Activate/deactivate material. *(Requires `master.manage` / Admin)*

### Suppliers & Vendors (`/api/v1/suppliers`)
- `GET /api/v1/suppliers` — Paginated list with contact, phone, email, and address. *(All authenticated roles)*
- `GET /api/v1/suppliers/{id}` — Single supplier by ID. *(All authenticated roles)*
- `POST /api/v1/suppliers` — Create supplier with unique name. *(Requires `master.manage` / Admin)*
- `PUT /api/v1/suppliers/{id}` — Update supplier details. *(Requires `master.manage` / Admin)*
- `PATCH /api/v1/suppliers/{id}/status` — Activate/deactivate supplier. *(Requires `master.manage` / Admin)*

### Transport Vehicles (`/api/v1/vehicles`)
- `GET /api/v1/vehicles` — Paginated list of fleet trucks, delivery vans, and forklifts. *(All authenticated roles)*
- `GET /api/v1/vehicles/{id}` — Single vehicle by ID. *(All authenticated roles)*
- `POST /api/v1/vehicles` — Create vehicle with unique vehicle number. *(Requires `master.manage` / Admin)*
- `PUT /api/v1/vehicles/{id}` — Update vehicle parameters. *(Requires `master.manage` / Admin)*
- `PATCH /api/v1/vehicles/{id}/status` — Activate/deactivate vehicle. *(Requires `master.manage` / Admin)*

### Transport Drivers (`/api/v1/drivers`)
- `GET /api/v1/drivers` — Paginated list of registered drivers. *(All authenticated roles)*
- `GET /api/v1/drivers/{id}` — Single driver by ID. *(All authenticated roles)*
- `POST /api/v1/drivers` — Create driver with phone and license number. *(Requires `master.manage` / Admin)*
- `PUT /api/v1/drivers/{id}` — Update driver profile. *(Requires `master.manage` / Admin)*
- `PATCH /api/v1/drivers/{id}/status` — Activate/deactivate driver. *(Requires `master.manage` / Admin)*

---

## 3. Dropdown Lookups (`/api/v1/lookups`)

Lightweight, high-performance lookup endpoints returning only active records, sorted by name:

- `GET /api/v1/lookups/categories` — Active categories
- `GET /api/v1/lookups/units` — Available units of measure
- `GET /api/v1/lookups/materials` — Active materials with code and unit abbreviation
- `GET /api/v1/lookups/suppliers` — Active suppliers
- `GET /api/v1/lookups/vehicles` — Active vehicles with vehicle type
- `GET /api/v1/lookups/drivers` — Active drivers with license number

---

## 4. Material Requests (`/api/v1/requests`) — Phase 3

*Permission: `request.create` (Employee, Admin). Managers and Checkers can read all requests but cannot create.*

| Method | Endpoint | Auth | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/requests` | All (scoped) | Paginated list. Employees see only own requests; Managers/Admins see all. Filters: `status`, `type`, `search`, `from`, `to`, `sortBy`. |
| `GET` | `/api/v1/requests/{id}` | Owner / Manager / Admin | Full request detail including items, inspection (Phase 4), approval (Phase 5), status history, and QR value. |
| `POST` | `/api/v1/requests` | Employee / Admin | Create `DRAFT` request. Body includes `requestType`, `supplierId` (IN), `destination` (OUT), `vehicleId`, `driverId`, `reason`, and `items[]`. |
| `PUT` | `/api/v1/requests/{id}` | Owner (DRAFT only) | Edit a draft request. Replaces all items atomically. |
| `POST` | `/api/v1/requests/{id}/submit` | Owner (DRAFT) | Submit request → `SUBMITTED` → `PENDING_CHECK` (auto). Dispatches notification to all active CHECKERs. |
| `POST` | `/api/v1/requests/{id}/cancel` | Owner (DRAFT/PENDING_CHECK) / Admin (any) | Cancel request with required reason. |
| `GET` | `/api/v1/requests/summary` | Authenticated | Counts per status (scoped like list). |

**Request Number Format:**
- IN requests: `REQ-IN-000001` (6-digit zero-padded, atomic sequence)
- OUT requests: `REQ-OUT-000001` (separate atomic sequence)

---

## 5. Physical Check Endpoints (`/api/v1/checks`) — Phase 4

*Permission: `check.inspect` mapped to CHECKER and ADMIN. Employees and Gate Operators receive `403`.*

| Method | Endpoint | Auth | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/checks/pending` | Checker / Admin | Paginated list of requests in `PENDING_CHECK`. Filters: `type`, `search`, `from`, `to`. Default order: oldest submitted first. Each row includes request no, type, requester, item count, waiting duration. |
| `GET` | `/api/v1/checks/{requestId}` | Checker / Admin | Full inspection detail: header, requester info, vehicle/driver, supplier or destination, per-item requested quantities, available stock (OUT), status timeline. |
| `POST` | `/api/v1/checks/{requestId}` | Checker / Admin | Submit inspection result. Body: `{ "result": "ACCEPTED"\|"REJECTED", "remarks": "string", "items": [{ "requestItemId", "actualQuantity", "remarks" }] }`. Accept → `CHECKED → PENDING_APPROVAL`; Reject → `REJECTED_CHECK`. |
| `GET` | `/api/v1/checks/history` | Checker / Admin | Paginated history of past inspections by the current user. |
| `GET` | `/api/v1/checks/summary` | Checker / Admin | Counts: pending now, checked today, rejected today, average wait time. |

**Business Rules:**
- Checker cannot inspect their own request (segregation of duties → `409`)
- `ACCEPTED` requires at least one `actualQuantity > 0`
- `REJECTED` requires `remarks` (min 5 chars)
- `actual ≤ requested` enforced by default (config: `Checks:AllowActualAboveRequested`)
- Variance remarks threshold configurable: `Checks:VarianceRemarksThresholdPercent`
- OUT stock warning is non-blocking; hard stock check deferred to Phase 6

---

## 6. Approval Endpoints (`/api/v1/approvals`) — Phase 5

*Permission: `approval.decide` mapped to MANAGER and ADMIN. Employees, Checkers, Gate Operators receive `403`.*

| Method | Endpoint | Auth | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/approvals/pending` | Manager / Admin | Paginated queue of requests in `PENDING_APPROVAL`. Filters: `type`, `search`, `hasVariance`, `from`, `to`. Default order: oldest checked first (FIFO). Each row includes request no, type, requester, checker, checked time, waiting duration, item count, variance flag. |
| `GET` | `/api/v1/approvals/{requestId}` | Manager / Admin | Full review detail: header, requester, vehicle/driver, supplier/destination, reason, items with **requested qty, actual qty, variance (diff & %)**, unit, `availableStock` (OUT), inspection panel (checker name, result, remarks, time), status timeline. |
| `POST` | `/api/v1/approvals/{requestId}/decide` | Manager / Admin | Submit decision. Body: `{ "action": "APPROVED"\|"REJECTED", "remarks": "string", "rowVersion": int }`. APPROVED → `PENDING_APPROVAL → APPROVED → READY_FOR_GATE`; REJECTED → `REJECTED_APPROVAL`. |
| `GET` | `/api/v1/approvals/history` | Manager / Admin | Paginated history of decisions made by the current user. Filters: `action`, `from`, `to`. |
| `GET` | `/api/v1/approvals/summary` | Manager / Admin | Metrics: `pendingCount`, `approvedToday`, `rejectedToday`, `avgWaitMinutes`, `oldestPendingMinutes`. |

**Business Rules:**
- Approver cannot be the requester OR the inspector of that request (segregation of duties → `409`)
- `REJECTED` requires `remarks` (min 5 chars)
- `APPROVED` remarks optional; required when `Approvals:RequireRemarksOnVariance = true` (default `false`) and items have variance
- OUT requests: stock warning is non-blocking; hard stock check deferred to Phase 6 gate
- Concurrency: `rowVersion` must match current DB value; mismatch → `409`
- Two parallel decisions: exactly one succeeds, the other gets `409`
- Stock and inventory transactions are **never touched** on approval (only at Phase 6 gate)

**Notifications on Approve:**
- Requester: `"Request {request_no} approved and ready for gate"`
- All active GATE_OPERATOR users: `"Request {request_no} is ready for gate {IN/OUT}"`

**Notifications on Reject:**
- Requester: rejection reason included in message

---

## 7. Notifications (`/api/v1/notifications`)

| Method | Endpoint | Auth | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/notifications` | Authenticated | Paginated notifications for the current user. Returns unread count. |
| `POST` | `/api/v1/notifications/{id}/read` | Authenticated | Mark a notification as read. |
| `POST` | `/api/v1/notifications/read-all` | Authenticated | Mark all unread notifications as read. |

---

## 8. Audit Logging

Every create, update, and status change automatically records an immutable row in `audit_logs`:
- `entity_name`: MaterialRequest, MaterialCategory, Unit, Material, Supplier, Vehicle, Driver
- `entity_id`: Entity UUID
- `action`: `CREATE`, `UPDATE`, `STATUS_CHANGE`, `SUBMIT`, `CANCEL`, `CHECK_ACCEPT`, `CHECK_REJECT`, `APPROVE`, `REJECT`
- `old_values`: JSON representation of previous entity state
- `new_values`: JSON representation of new entity state
- `user_id`: Authenticated user UUID
- `ip_address`: Client IP address
- `created_at`: UTC timestamp

---

## 9. Gate Operations & Inventory Movement (`/api/v1/gate`)

All endpoints require `gate.confirm` permission (GATE_OPERATOR and ADMIN roles).

| Method | Endpoint | Auth | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v1/gate/lookup/{requestNo}` | Gate / Admin | Look up request by number. Input normalized. Returns `allowedAction` (`CONFIRM_IN`, `CONFIRM_OUT`, `NONE`) and `blockReason`. |
| `POST` | `/api/v1/gate/confirm` | Gate / Admin | **Only action that moves stock.** Atomic row-locked update of stock and immutable transaction ledger. Advances to `COMPLETED`. |
| `GET` | `/api/v1/gate/ready` | Gate / Admin | Paginated queue of requests in `READY_FOR_GATE`, sorted oldest approved first. |
| `GET` | `/api/v1/gate/history` | Gate / Admin | Paginated history of confirmed gate transactions. |
| `GET` | `/api/v1/gate/summary` | Gate / Admin | Summary KPIs: ready count, completed today IN/OUT, average time to gate. |
| `GET` | `/api/v1/requests/{id}/qr` | Owner/Mgr/Admin/Gate | Returns PNG QR code encoding the clean request number. |

**Gate Rules & Guarantees:**
- Segregation of duties: operator cannot confirm their own request (returns `403`).
- Single atomic database transaction locks request and `inventory_stock` in ascending `material_id` order to prevent deadlocks.
- Immutable ledger trigger on `inventory_transactions` forbids `UPDATE` and `DELETE`.
- Concurrency control: stale `rowVersion` returns `409 CONFLICT`.
- Dispatches `GATE_CONFIRMED` notification to requester, and `LOW_STOCK_ALERT` to managers and admins if stock falls below minimum.

