# API Contract

Base:
`/api`

## Auth

POST /api/auth/register
POST /api/auth/login
POST /api/auth/refresh
GET  /api/auth/me

Login returns JWT.

## Users/Roles

GET    /api/users
POST   /api/users
GET    /api/users/{id}
PUT    /api/users/{id}
PATCH  /api/users/{id}/status

GET    /api/roles
POST   /api/roles
PUT    /api/roles/{id}

Admin only for management endpoints.

## Materials

GET    /api/materials
POST   /api/materials
GET    /api/materials/{id}
PUT    /api/materials/{id}
PATCH  /api/materials/{id}/status

GET    /api/material-categories
POST   /api/material-categories

GET    /api/units
POST   /api/units

## Suppliers

GET    /api/suppliers
POST   /api/suppliers
GET    /api/suppliers/{id}
PUT    /api/suppliers/{id}

## Requests

POST   /api/requests
GET    /api/requests
GET    /api/requests/{id}
PUT    /api/requests/{id}
POST   /api/requests/{id}/submit
POST   /api/requests/{id}/cancel

Filters:
- type
- status
- requestedBy
- material
- dateFrom
- dateTo
- requestNo

## Checker

GET  /api/checker/pending
GET  /api/checker/requests/{id}
POST /api/checker/requests/{id}/verify

Verify payload:
- result
- item actual quantities
- remarks

Only authorized checker can perform verification.

## Manager

GET  /api/approvals/pending
GET  /api/approvals/{requestId}
POST /api/approvals/{requestId}/approve
POST /api/approvals/{requestId}/reject

## Gate

GET  /api/gate/lookup/{requestNo}
GET  /api/gate/qr/{qrValue}
POST /api/gate/requests/{id}/confirm

Confirm payload:
- scanType
- action
- remarks

Backend validates:
- request exists
- request is APPROVED/READY_FOR_GATE
- request type matches action
- not already completed
- quantities valid
- OUT has sufficient stock

Then in one database transaction:
1. Create GateTransaction
2. Create InventoryTransaction
3. Update InventoryStock
4. Update request status COMPLETED
5. Create AuditLog

## Inventory

GET /api/inventory
GET /api/inventory/{materialId}
GET /api/inventory/transactions
POST /api/inventory/adjustment

Adjustments should be admin-only and require a reason.

## Reports

GET /api/reports/stock
GET /api/reports/in-out
GET /api/reports/requests
GET /api/reports/audit
GET /api/reports/dashboard

Support date/material/type filters.

## Notifications

GET  /api/notifications
POST /api/notifications/{id}/read

## AI Service

Python service should be isolated from core workflow.

Possible endpoints:
GET  /ai/health
POST /ai/forecast
POST /ai/anomaly-detection
POST /ai/ocr
POST /ai/assistant

AI must not directly modify stock.
Core .NET API remains the authority for business transactions.
