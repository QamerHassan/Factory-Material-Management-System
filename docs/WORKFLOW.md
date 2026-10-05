# Material Request Workflow — Status Machine

## Overview

Every material request follows a strict, linear state machine. No controller or service may set `status` directly — all transitions go through `RequestWorkflowService.TransitionInternalAsync()` which writes a `request_status_history` row and an `audit_logs` row in the same database transaction.

---

## Status Table

| Status | Meaning | Next Allowed Statuses |
|---|---|---|
| `DRAFT` | Created by employee; editable | `SUBMITTED`, `CANCELLED` |
| `SUBMITTED` | Submitted by employee | `PENDING_CHECK` (auto) |
| `PENDING_CHECK` | Awaiting physical inspection by Checker | `CHECKED`, `REJECTED_CHECK`, `CANCELLED` |
| `REJECTED_CHECK` | Checker rejected physical inspection | `CANCELLED` |
| `CHECKED` | Physical inspection passed | `PENDING_APPROVAL` (auto) |
| `PENDING_APPROVAL` | Awaiting manager authorization | `APPROVED`, `REJECTED_APPROVAL` |
| `REJECTED_APPROVAL` | Manager rejected the request | `CANCELLED` |
| `APPROVED` | Manager approved | `READY_FOR_GATE` (auto) |
| `READY_FOR_GATE` | Gate operator can now process | `COMPLETED` |
| `COMPLETED` | Materials moved through gate | _(terminal)_ |
| `CANCELLED` | Cancelled at any allowed stage | _(terminal)_ |

---

## State Diagram

```
DRAFT ──────────────────────────────────────────────────────► CANCELLED
  │                    ▲          ▲          ▲          ▲
  ▼                    │          │          │          │
SUBMITTED ──► PENDING_CHECK ──► REJECTED_CHECK ────────┘
                  │
                  ▼
               CHECKED ──► PENDING_APPROVAL ──► REJECTED_APPROVAL ──► CANCELLED
                                  │
                                  ▼
                               APPROVED ──► READY_FOR_GATE ──► COMPLETED
```

---

## Request Number Format

| Type | Format | Example |
|---|---|---|
| Incoming (IN) | `REQ-IN-NNNNNN` | `REQ-IN-000001` |
| Outgoing (OUT) | `REQ-OUT-NNNNNN` | `REQ-OUT-000001` |

Numbers are zero-padded to 6 digits. Counters are stored in the `number_sequences` table and incremented atomically with `UPDATE ... RETURNING last_value` to prevent collisions under concurrent load.

---

## Cancellation Rules

| Role | Cancellable Statuses |
|---|---|
| **EMPLOYEE** (own request) | `DRAFT`, `PENDING_CHECK` |
| **ADMIN** | Any except `COMPLETED` and `CANCELLED` |

Cancel always requires a non-empty reason string (≤ 500 chars).

---

## Submit Business Rules

1. At least **1 item** required.
2. Max **50 items** per request.
3. No duplicate materials within the same request (`uq_request_material`).
4. **IN** requests require `supplier_id`.
5. **OUT** requests require `destination`.
6. Both IN and OUT require `vehicle_id`, `driver_id`, and `reason`.
7. All referenced supplier/vehicle/driver must be **active**.
8. All materials must be **active**.
9. OUT requests show `availableStock` per item and `stockWarning = true` when quantity exceeds stock — but this does **not** block submission. The hard stock check happens at the Gate (Phase 6).

---

## Automatic Transitions

These transitions happen immediately and synchronously as part of the same database transaction:

| Trigger | Automatic Follow-on |
|---|---|
| Employee submits | `SUBMITTED` → `PENDING_CHECK` |
| Checker passes inspection | `CHECKED` → `PENDING_APPROVAL` |
| Manager approves | `APPROVED` → `READY_FOR_GATE` |

---

## QR Code

On submit, a `qr_codes` row is inserted with `qr_value = request_no`. The QR **image** is generated and displayed in Phase 6. The value is returned in `GET /requests/{id}` as `qrValue`.

---

## Notifications

| Event | Notified Roles |
|---|---|
| Request submitted | All active `CHECKER` users |
| Request checked (Phase 4) | All active `MANAGER` users |
| Request approved (Phase 5) | Requester + `GATE_OPERATOR` users |
| Gate completed (Phase 6) | Requester |

---

## Phase Roadmap

| Phase | Scope |
|---|---|
| ✅ Phase 1 | Auth, JWT, RBAC, seeder |
| ✅ Phase 2 | Swagger, master data CRUD |
| ✅ Phase 3 | Request CREATE/SUBMIT/CANCEL + Employee workflow |
| ✅ Phase 4 | Checker inspection workflow |
| ✅ Phase 5 | Manager approval workflow |
| Phase 6 | Gate operator + QR scan + stock update |
| Phase 7 | Reports, dashboards, audit UI |
