# UI / UX Specification

## General

Style:
- Clean modern factory/ERP dashboard
- Professional
- Responsive
- Touch friendly
- Clear status badges
- Minimal unnecessary animation
- Fast navigation

Do not make every screen visually complex.

## Main Navigation

Admin:
Dashboard
Users
Roles/Permissions
Materials
Categories
Suppliers
Vehicles
Drivers
Requests
Inventory
Reports
Audit Logs
Settings

Employee:
Dashboard
Create IN
Create OUT
My Requests
Notifications

Checker:
Dashboard
Pending Checks
Checked History

Manager:
Dashboard
Pending Approvals
Approval History
Reports

Gate Operator:
Gate Dashboard
Scan QR
Manual Lookup
Gate History

## Dashboard

Show:
- Current total stock
- Low-stock materials
- Pending checks
- Pending approvals
- Ready for gate
- Today's IN
- Today's OUT
- Recent transactions

Cards should be clickable where useful.

## Request Form

IN fields:
- Supplier
- Material line items
- Quantity
- Unit
- Vehicle
- Driver
- Reason

OUT fields:
- Material line items
- Quantity
- Unit
- Destination
- Vehicle
- Driver
- Reason

Allow multiple material items.

Buttons:
Save Draft
Submit
Cancel

After submit show:
- Request number
- QR code
- Current status

## Checker Screen

Show:
- Request information
- Supplier/destination
- Material
- Requested quantity
- Input actual quantity
- Difference
- Vehicle/driver
- Comments

Actions:
Accept
Reject

## Manager Screen

Show:
- Request
- Checker result
- Requested vs actual quantities
- Comments
- Audit/history

Actions:
Approve
Reject

## Gate Screen

Large mobile-friendly interface.

Primary actions:
1. Scan QR
2. Enter Request No.

After lookup show:
- Request number
- IN/OUT
- Status
- Material
- Quantity
- Supplier/destination
- Vehicle
- Driver
- Approval state

Confirm button only enabled if backend says request is valid.

## Inventory

Table:
Material
Current Stock
Unit
Reorder Level
Status
Last Updated

Status examples:
IN STOCK
LOW STOCK
OUT OF STOCK

## Reports

Date filters.
Material filters.
IN/OUT filters.
Status filters.

Export:
- CSV/Excel
- PDF later if needed

## Mobile Rules

- Buttons minimum comfortable touch area.
- Avoid wide tables on phone; use cards or horizontal scrolling.
- QR scanner should occupy useful screen area.
- Gate confirmation should be obvious but not dangerously easy to double-submit.
- Show success/failure clearly.
