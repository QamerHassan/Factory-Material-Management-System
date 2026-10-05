# QUICK CONTEXT — READ THIS FIRST

Project: Factory Material Management & Tracking System

Stack:
Next.js + React + TypeScript + Tailwind
.NET 8 Web API + EF Core + JWT
PostgreSQL
Python FastAPI AI service

Main users:
Admin, Employee/Requester, Checker/Inspector, Manager/Approver, Gate Operator

Core flow:
Create Request
-> Checker
-> Manager Approval
-> Gate QR/Manual Confirmation
-> Inventory Transaction
-> Current Stock Update

Two workflows:
IN = receiving material
OUT = dispatching material

Critical rule:
Stock changes ONLY after successful gate confirmation.

Core tables:
Users
Roles
Permissions
UserRoles
RolePermissions
MaterialCategories
Units
Materials
Suppliers
Vehicles
Drivers
MaterialRequests
RequestItems
Inspections
ApprovalHistory
GateTransactions
InventoryTransactions
InventoryStock
QRCodes
Notifications
AuditLogs

Optional AI tables:
StockForecasts
Anomalies
SupplierInvoices

Mobile:
Use responsive/PWA-friendly Next.js in phase 1.
No separate native app initially.

Development:
Implement phase-by-phase.
Do not redesign architecture.
Do not hardcode business decisions.
Backend enforces authorization and workflow.
Use EF Core migrations.
Test after each meaningful change.

First implementation target:
Phase 0 -> Phase 1 authentication -> Phase 2 master data.
