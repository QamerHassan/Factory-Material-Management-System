# Implementation Plan / Task Order

Follow this order. Do not jump randomly.

## Phase 0 — Setup
[ ] Create repository structure
[ ] Create Next.js frontend
[ ] Create .NET 8 API
[ ] Create FastAPI service
[ ] Configure PostgreSQL connection
[ ] Create .env examples
[ ] Add README with run commands

Acceptance:
All three services start without errors.

## Phase 1 — Authentication
[ ] Users entity
[ ] Roles
[ ] Permissions
[ ] JWT login
[ ] Password hashing
[ ] Current-user endpoint
[ ] Protected API endpoints
[ ] Role-based frontend navigation

Acceptance:
A user can login and sees only permitted modules.

## Phase 2 — Master Data
[ ] Categories
[ ] Units
[ ] Materials
[ ] Suppliers
[ ] Vehicles
[ ] Drivers

Acceptance:
Admin can CRUD master data.

## Phase 3 — Requests
[ ] MaterialRequest entity
[ ] RequestItem entity
[ ] IN form
[ ] OUT form
[ ] Draft
[ ] Submit
[ ] Request number generation
[ ] QR generation
[ ] Request list/detail

Acceptance:
Employee can create and submit IN/OUT requests.

## Phase 4 — Checker
[ ] Pending checker list
[ ] Request detail
[ ] Actual quantity
[ ] Accept/reject
[ ] Inspection history
[ ] Status transitions

Acceptance:
Only valid pending requests can be checked.

## Phase 5 — Manager
[ ] Pending approval list
[ ] Approval detail
[ ] Approve
[ ] Reject
[ ] Approval history
[ ] Notifications

Acceptance:
Only CHECKED requests can enter approval and only approved requests reach gate.

## Phase 6 — Gate
[ ] QR scanner
[ ] Manual request lookup
[ ] Gate validation
[ ] Gate confirmation
[ ] Duplicate prevention
[ ] Gate history

Acceptance:
Only approved READY_FOR_GATE requests can be completed.

## Phase 7 — Inventory
[ ] InventoryTransaction
[ ] InventoryStock
[ ] IN stock update
[ ] OUT stock update
[ ] Stock validation
[ ] Adjustment
[ ] Inventory history
[ ] Low stock status

Acceptance:
Every completed gate movement has exactly one corresponding inventory movement.

## Phase 8 — Audit / Reports
[ ] Audit logs
[ ] Dashboard
[ ] Stock report
[ ] IN/OUT report
[ ] Request report
[ ] Export

## Phase 9 — AI
[ ] FastAPI health
[ ] Forecasting
[ ] Anomaly detection
[ ] OCR
[ ] Assistant

## Phase 10 — Production
[ ] Docker
[ ] HTTPS
[ ] Environment variables
[ ] Database backup
[ ] Logging
[ ] Error monitoring
[ ] Security review
[ ] Mobile testing
[ ] Load/basic performance testing

## Definition of Done

A task is NOT done just because code exists.

Done means:
- builds successfully
- no obvious runtime errors
- API validation exists
- authorization exists
- database migration works
- UI handles loading/error/empty states
- happy path tested
- rejection/duplicate/invalid cases tested
- no secrets committed
- existing features still work
