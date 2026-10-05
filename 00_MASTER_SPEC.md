# Factory Material Management & Tracking System
## MASTER SPEC FOR ANTIGRAVITY

## 1. Goal
Build a production-ready factory material management system that tracks material IN and OUT from request creation through physical checking, manager approval, gate confirmation, and final inventory update.

The system must support:
- Desktop + mobile responsive web UI
- QR scanning + manual request entry
- Role-based access
- IN and OUT material workflows
- Checker verification with actual quantity
- Manager approval/rejection
- Gate operator confirmation
- Real-time/current stock
- Complete transaction history and audit trail
- Reports and dashboards
- Notifications
- Future AI integration for forecasting, anomaly detection, OCR and assistant

## 2. Fixed Technology Stack
Frontend:
- Next.js
- React
- TypeScript
- Tailwind CSS
- Axios
- Responsive/PWA-friendly UI
- QR scanning using browser/mobile camera

Backend:
- .NET 8 Web API
- Entity Framework Core
- JWT authentication
- Role/permission authorization
- REST API

Database:
- PostgreSQL

AI service:
- Python
- FastAPI
- pandas/numpy/scikit-learn initially
- OCR can be added later

Do NOT replace these technologies without an explicit requirement.

## 3. Core Principle
The workflow is:

Employee creates request
-> Submit
-> Checker verifies physically
-> Manager approves/rejects
-> Gate operator scans QR/manual request
-> Gate confirms IN/OUT
-> Inventory transaction is created
-> Current stock is updated
-> Audit/notification/report data is available

IMPORTANT:
- Creating a request does NOT change stock.
- Checker verification does NOT change stock.
- Manager approval does NOT change stock.
- ONLY successful gate confirmation creates the final inventory movement.
- InventoryTransactions are the historical source of truth.
- InventoryStock is the current balance/cache.

## 4. User Roles

### Admin
- Full access
- Manage users
- Manage roles/permissions
- Manage materials/categories/units/suppliers
- View reports
- System settings
- Audit logs

### Employee / Requester
- Create IN requests
- Create OUT requests
- View own requests
- View request status/history
- Limited reports

### Checker / Inspector
- View pending checks
- Physical verification
- Enter actual quantity
- Accept/reject
- Add comments

### Manager / Approver
- View pending approvals
- Approve/reject
- Add comments
- View reports
- Manage approval workflow

### Gate Operator
- Scan QR
- Manual request lookup
- Verify approval
- Confirm IN/OUT
- Record gate time/details

## 5. Request Status Lifecycle

DRAFT
-> SUBMITTED
-> PENDING_CHECK
-> CHECKED
-> PENDING_APPROVAL
-> APPROVED
-> READY_FOR_GATE
-> COMPLETED

Rejection paths:
PENDING_CHECK -> REJECTED_CHECK
PENDING_APPROVAL -> REJECTED_APPROVAL

Other optional states:
CANCELLED

Never allow arbitrary status changes from the frontend. Backend must enforce valid transitions.

## 6. IN Flow

1. Employee creates IN request:
   - Material
   - Requested quantity
   - Supplier
   - Vehicle/driver
   - Reason
2. Request is submitted.
3. Checker verifies physical material.
4. Checker enters actual quantity and result.
5. Manager reviews checked request.
6. Manager approves/rejects.
7. Approved request becomes READY_FOR_GATE.
8. Gate operator scans QR or enters request number.
9. Backend verifies request is approved and not already completed.
10. Gate operator confirms IN.
11. InventoryTransaction is created with actual confirmed quantity.
12. InventoryStock increases.
13. Request becomes COMPLETED.
14. Audit log + notification are recorded.

## 7. OUT Flow

1. Employee creates OUT request:
   - Material
   - Requested quantity
   - Destination
   - Vehicle/driver
   - Reason
2. Submit.
3. Checker verifies material physically.
4. Checker enters actual quantity/result.
5. Manager approves/rejects.
6. Request becomes READY_FOR_GATE.
7. Gate scans QR/manual request.
8. Backend checks approval and stock availability.
9. Gate confirms OUT.
10. InventoryTransaction is created.
11. InventoryStock decreases.
12. Request becomes COMPLETED.
13. Audit + notification recorded.

Backend must prevent OUT quantity greater than available stock unless an explicit admin override feature is later introduced.

## 8. QR Rules

Every submitted request should have a unique QR identifier.

QR can encode a safe request reference such as:
REQ-IN-000001

Do not put sensitive data or authorization decisions inside the QR itself.

When scanned:
QR -> request lookup -> backend validation -> current status/approval check -> allowed gate action.

Manual request number lookup must provide the same validation as QR scanning.

## 9. Mobile Requirement

The same frontend must work on:
- Desktop
- Tablet
- Android phone
- iPhone browser

Gate and checker screens must be touch-friendly.

QR scanner must request camera permission and work in HTTPS production environments.

Do not create a separate mobile app in phase 1. Build responsive/PWA-friendly Next.js frontend first.

## 10. Non-Goals for Phase 1

Do not overbuild:
- Complex accounting
- Payroll
- Purchasing/PO system
- Full ERP
- Advanced AI model training
- WhatsApp automation
- Native Android/iOS app

These can be future modules.

## 11. Delivery Strategy

Build incrementally:

Phase 1:
Project setup + auth + roles

Phase 2:
Master data

Phase 3:
IN/OUT requests

Phase 4:
Checker workflow

Phase 5:
Manager approval

Phase 6:
QR/gate workflow

Phase 7:
Inventory

Phase 8:
Reports/audit/notifications

Phase 9:
AI service integration

Phase 10:
Testing + production hardening

At each phase:
- Keep existing functionality working.
- Run/build/test before moving forward.
- Do not rewrite unrelated code.
