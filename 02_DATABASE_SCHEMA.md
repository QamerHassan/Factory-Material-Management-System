# Database Schema

Use PostgreSQL + EF Core migrations.

## Core Security Tables

### Users
- Id PK
- Name
- Email unique
- PasswordHash
- EmployeeCode unique nullable
- Department nullable
- IsActive
- CreatedAt
- UpdatedAt

### Roles
- Id PK
- Name unique
- Description

### Permissions
- Id PK
- Name unique
- Description

### UserRoles
- UserId FK Users
- RoleId FK Roles
- Composite/unique constraint

### RolePermissions
- RoleId FK Roles
- PermissionId FK Permissions
- Composite/unique constraint

## Master Data

### MaterialCategories
- Id PK
- Name
- Description
- IsActive
- CreatedAt

### Units
- Id PK
- Name
- Symbol
- IsActive

### Materials
- Id PK
- MaterialCode unique
- Name
- CategoryId FK
- UnitId FK
- Description
- MinimumStock
- MaximumStock
- ReorderLevel
- QRCode nullable
- IsActive
- CreatedAt
- UpdatedAt

### Suppliers
- Id PK
- SupplierCode unique
- Name
- ContactPerson
- Phone
- Email
- Address
- IsActive
- CreatedAt

### Vehicles
- Id PK
- VehicleNumber unique
- VehicleType
- OwnerName nullable
- IsActive

### Drivers
- Id PK
- Name
- Phone
- LicenseNumber nullable
- IsActive

## Workflow Tables

### MaterialRequests
- Id PK
- RequestNo unique
- RequestType: IN / OUT
- RequestedById FK Users
- SupplierId nullable FK Suppliers
- Destination nullable
- VehicleId nullable FK Vehicles
- DriverId nullable FK Drivers
- Reason
- Status
- QRCodeValue unique
- CreatedAt
- SubmittedAt nullable
- CompletedAt nullable
- RejectionReason nullable

### RequestItems
- Id PK
- RequestId FK MaterialRequests
- MaterialId FK Materials
- RequestedQuantity
- ActualQuantity nullable
- UnitId FK Units
- Remarks
- Unique/index RequestId + MaterialId if duplicate material lines are not allowed

### Inspections
- Id PK
- RequestId FK
- CheckerId FK Users
- InspectionDate
- Result: ACCEPTED / REJECTED / PARTIAL
- Remarks
- CreatedAt

### ApprovalHistory
- Id PK
- RequestId FK
- ApproverId FK Users
- Action: APPROVED / REJECTED
- Comments
- ActionDate

### GateTransactions
- Id PK
- RequestId FK
- GateOperatorId FK Users
- ScanType: QR / MANUAL
- Action: IN / OUT
- VehicleNumberSnapshot nullable
- EntryTime nullable
- ExitTime nullable
- Remarks
- CreatedAt

## Inventory Tables

### InventoryTransactions
- Id PK
- RequestId nullable FK
- MaterialId FK
- TransactionType: IN / OUT / ADJUSTMENT
- Quantity
- UnitId FK
- TransactionDate
- CreatedById FK Users
- Remarks
- ReferenceNo
- CreatedAt

This is the immutable movement/history record.

### InventoryStock
- Id PK
- MaterialId FK unique
- Quantity
- UpdatedAt

Current balance.

Use transaction + database transaction/atomic operation when creating InventoryTransaction and updating InventoryStock.

## System Tables

### QRCodes
- Id PK
- QRValue unique
- EntityType
- EntityId
- IsActive
- CreatedAt

### Notifications
- Id PK
- UserId FK
- Title
- Message
- Type
- IsRead
- CreatedAt
- ReadAt nullable

### AuditLogs
- Id PK
- UserId nullable FK
- Action
- EntityType
- EntityId
- OldValue JSONB nullable
- NewValue JSONB nullable
- IPAddress nullable
- CreatedAt

## Optional AI Tables

### StockForecasts
- Id
- MaterialId
- ForecastDate
- PredictedQuantity
- Confidence nullable
- ModelVersion
- CreatedAt

### Anomalies
- Id
- EntityType
- EntityId
- AnomalyType
- Severity
- Description
- DetectedAt
- Status

### SupplierInvoices
- Id
- SupplierId
- InvoiceNumber
- InvoiceDate
- FileUrl
- TotalAmount nullable
- OCRStatus
- CreatedAt

## Important Constraints

1. MaterialCode unique.
2. RequestNo unique.
3. QRCodeValue unique.
4. Email unique where applicable.
5. InventoryStock one row per material.
6. Quantities must be > 0 for normal requests.
7. OUT gate confirmation cannot exceed current stock.
8. Completed request cannot be processed again.
9. Rejected request cannot reach gate.
10. Stock changes only after successful gate confirmation.
11. Use UTC timestamps in database; convert for display if needed.
12. Add indexes on RequestNo, QRCodeValue, Status, MaterialCode, CreatedAt, MaterialId.
