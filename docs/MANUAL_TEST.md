# Manual Walkthrough & End-to-End Verification Guide

This guide walks through the complete end-to-end verification of the Factory Material Management System across all user roles, covering both Incoming (IN) and Outgoing (OUT) workflows, gate confirmation, and stock verification in pgAdmin/psql.

---

## 1. Demo Credentials

| Role | Username | Password | Key Capabilities |
|---|---|---|---|
| **Admin** | `admin` | `5121472` (or `Admin123!`) | Full system management, master data, reconciliation |
| **Employee** | `employee` | `Employee123!` | Create, edit, submit, cancel requests; view QR gate pass |
| **Checker** | `checker` | `Checker123!` | Physical inspection, record actual quantities and remarks |
| **Manager** | `manager` | `Manager123!` | Review inspections and variances, approve/reject requests |
| **Gate Operator** | `gate` | `Gate123!` | QR code scanning, vehicle/driver verification, stock confirmation |

---

## 2. End-to-End Walkthrough: IN Workflow (Stock Inflow)

### Step 1: Create and Submit IN Request (Employee)
1. Navigate to `http://localhost:3000/login` and log in as `employee` / `Employee123!`.
2. Go to **New Request** (`/employee/requests/new`).
3. Select **Request Type**: `IN (Incoming Material)`.
4. Choose Supplier: `Apex Industrial Supplies`.
5. Select Vehicle: `TRK-01` and Driver: `Robert Fox`.
6. Add Item: Material `Steel Rebar 12mm` (`RM-STL-001`), Quantity `50.000`.
7. Enter Reason: `Routine manufacturing replenishment`.
8. Click **Submit Request**.
9. Status advances: `DRAFT` &rarr; `PENDING_CHECK`. Note down the generated request number (e.g. `REQ-IN-000001`).

### Step 2: Physical Inspection (Checker)
1. Log in as `checker` / `Checker123!`.
2. Navigate to **Pending Inspections** (`/checker/pending`).
3. Locate `REQ-IN-000001` and click **Inspect**.
4. Enter Actual Quantity: `50.000` (zero variance) and Remarks: `Physical goods verified in intact bundle`.
5. Click **Pass & Submit Inspection**.
6. Status advances: `CHECKED` &rarr; `PENDING_APPROVAL`.

### Step 3: Authorization (Manager)
1. Log in as `manager` / `Manager123!`.
2. Navigate to **Pending Approvals** (`/manager/pending`).
3. Locate `REQ-IN-000001` and click **Review**.
4. Verify inspection details and 0% variance.
5. Enter Remarks: `Authorized for intake`. Click **Approve**.
6. Status advances: `APPROVED` &rarr; `READY_FOR_GATE`.

### Step 4: Physical Gate Verification & Confirmation (Gate Operator)
1. Log in as `gate` / `Gate123!`.
2. Go to **Gate Operations** (`/gate`).
3. Enter `REQ-IN-000001` in the lookup field (or scan using camera).
4. Verify vehicle number (`TRK-01`) and driver (`Robert Fox`).
5. Confirm quantity `50.000`. Select Scan Method `QR` (or `MANUAL`).
6. Click **Confirm Passage**.
7. Status advances to `COMPLETED`. The Confirmation Receipt modal opens showing `Stock Before: X` &rarr; `Stock After: X + 50.000`.

---

## 3. End-to-End Walkthrough: OUT Workflow (Stock Outflow)

### Step 1: Create and Submit OUT Request (Employee)
1. Log in as `employee` / `Employee123!`.
2. Go to **New Request** (`/employee/requests/new`).
3. Select **Request Type**: `OUT (Outgoing Material)`.
4. Destination: `Assembly Line Plant B`.
5. Vehicle: `VAN-02`, Driver: `Carlos Morales`.
6. Item: `Steel Rebar 12mm` (`RM-STL-001`), Quantity `20.000`.
7. Reason: `Production batch issue`.
8. Submit &rarr; status becomes `PENDING_CHECK`. Note request number (e.g. `REQ-OUT-000002`).

### Step 2: Inspection & Approval
1. Log in as `checker` / `Checker123!`, inspect quantity `20.000`, click **Pass & Submit**.
2. Log in as `manager` / `Manager123!`, review, click **Approve** &rarr; becomes `READY_FOR_GATE`.

### Step 3: Gate Confirmation (Gate Operator)
1. Log in as `gate` / `Gate123!`.
2. Go to `/gate`, look up `REQ-OUT-000002`.
3. Notice Available Stock is shown in real-time.
4. Confirm quantity `20.000` &rarr; Click **Confirm Passage**.
5. Status becomes `COMPLETED`. Receipt displays stock reduction by `20.000`.

---

## 4. Verification Queries (pgAdmin / psql)

Run these queries in pgAdmin or psql to verify database integrity:

```sql
-- 1. Compare inventory_stock against the sum of inventory_transactions
SELECT 
    m.material_code,
    m.name,
    s.quantity AS stock_balance,
    COALESCE(SUM(
        CASE 
            WHEN t.transaction_type IN ('IN', 'ADJUSTMENT') THEN t.quantity 
            ELSE -t.quantity 
        END
    ), 0) AS ledger_sum,
    (s.quantity - COALESCE(SUM(
        CASE 
            WHEN t.transaction_type IN ('IN', 'ADJUSTMENT') THEN t.quantity 
            ELSE -t.quantity 
        END
    ), 0)) AS difference
FROM materials m
JOIN inventory_stock s ON m.id = s.material_id
LEFT JOIN inventory_transactions t ON m.id = t.material_id
GROUP BY m.material_code, m.name, s.quantity
ORDER BY m.material_code;

-- 2. Inspect the immutable ledger for a specific material
SELECT 
    t.created_at,
    t.transaction_type,
    t.quantity,
    t.quantity_before,
    t.quantity_after,
    r.request_no,
    u.full_name AS performed_by
FROM inventory_transactions t
JOIN materials m ON t.material_id = m.id
LEFT JOIN material_requests r ON t.request_id = r.id
JOIN users u ON t.performed_by = u.id
WHERE m.material_code = 'RM-STL-001'
ORDER BY t.created_at ASC;

-- 3. Verify that requests in PENDING_CHECK / PENDING_APPROVAL / READY_FOR_GATE created NO ledger rows
SELECT 
    r.request_no, 
    r.status, 
    COUNT(t.id) AS transaction_count
FROM material_requests r
LEFT JOIN inventory_transactions t ON r.id = t.request_id
WHERE r.status != 'COMPLETED'
GROUP BY r.request_no, r.status;
-- Expected result: transaction_count is 0 for all non-completed requests.
```

---

## 5. How to Test Camera QR Scanner on a Phone over HTTPS

Browsers restrict camera access (`navigator.mediaDevices.getUserMedia`) to **Secure Contexts** (`https://` or `localhost`). When testing from a mobile phone connected to the same LAN as your development PC, `http://<LAN_IP>:3000` will be blocked by Chrome/Safari.

### Option A: Next.js Experimental HTTPS (Recommended)
Next.js supports built-in local HTTPS with automatic self-signed certificate generation:

```bash
cd frontend
npm run dev -- --experimental-https
```
1. Open the output HTTPS URL (e.g. `https://192.168.1.X:3000/gate`) on your mobile device.
2. Accept the self-signed certificate warning ("Proceed to website").
3. Grant camera permissions when prompted.

### Option B: Cloudflare Tunnel / LocalTunnel / Ngrok
Expose your local frontend and backend securely without certificate warnings:

```bash
# Using Cloudflare Quick Tunnels
npx cloudflared tunnel --url http://localhost:3000
```
Open the generated `https://<random-subdomain>.trycloudflare.com` URL on your mobile phone.

### Option C: Chrome Unsecure Origins Flag (Android Chrome only)
1. On phone Chrome, navigate to: `chrome://flags/#unsafely-treat-insecure-origin-as-secure`
2. Add your development server URL: `http://<your-pc-ip>:3000`
3. Enable and relaunch Chrome. Camera access will now be allowed over plain HTTP.

---

## 6. AI Advisory Feature Verification (Phase 9)

All AI features are strictly advisory and never directly modify inventory, stock, or approval chains.

### 6.1 Real-Time Request Hint (Employee)
1. Log in as `employee` / `Employee123!`.
2. Go to **New Request** (`/employee/requests/new`).
3. Select `OUT (Outgoing Material)`. Choose material `Steel Rebar 12mm`.
4. Enter a quantity exceeding available stock (e.g. `999999`).
5. Observe the dynamic hint card displayed below the quantity input:
   - Level: `CAUTION`
   - Message: `⚠️ The requested quantity exceeds available stock after pending orders...`
6. Enter a valid small quantity (e.g. `5`).
7. Observe the updated hint indicating stock coverage or historical context.
8. Submit the request: Verify the request is created normally without any blocking.

### 6.2 AI Reorder Suggestions (Admin / Manager)
1. Log in as `admin` (`admin` / `5121472`) or `manager` (`manager` / `Manager123!`).
2. Navigate to **AI Insights &rarr; Reorder Suggestions** (`/admin/ai/suggestions`).
3. Verify the advisory banner is displayed.
4. Verify materials below minimum stock appear with `CRITICAL` or `HIGH` priority.
5. Confirm that units of measure are displayed accurately and no cross-unit arithmetic is performed.

### 6.3 Demand Forecasting (Admin / Manager)
1. Navigate to **AI Insights &rarr; Demand Forecast** (`/admin/ai/forecast`).
2. Select an active material (e.g. `RM-STL-001`).
3. Choose a forecast horizon (e.g. 14 or 30 days).
4. Verify the rendered chart and prediction points with upper/lower statistical confidence bounds.
5. Notice the advisory disclaimer banner on every prediction card.

### 6.4 Anomaly Detection (Admin / Manager)
1. Navigate to **AI Insights &rarr; Anomaly Detection** (`/admin/ai/anomalies`).
2. Run an inventory audit scan.
3. Review flagged materials (e.g. sudden spikes in OUT transactions, unusual frequency, or idle materials).
4. Verify that each anomaly includes an explanation, severity rating, and advisory tag.

### 6.5 Graceful Degradation / AI Service Offline Test
1. Stop the FastAPI AI service (`taskkill` or stop uvicorn on port 8000).
2. Attempt to create a new material request as `employee`: Notice request creation succeeds seamlessly.
3. Access `/admin/ai/suggestions` as `admin`: Notice that instead of a crash or 500 error, an advisory fallback notice (`AI service is currently unavailable`) is cleanly displayed.
4. Core gate confirmation and inventory transactions proceed without any impact.

---

## 7. Invariant Verification & Disaster Recovery Drill (Phase 10)

### 7.1 Automated Invariant Check
Run the automated invariant verification script against the active database:
```bash
python scripts/backup_restore.py verify
```
Expected result:
- Check 1 (Stock vs Ledger): Exactly 0 mismatched rows returned.
- Check 2 (Non-negative Stock): 0 negative quantities.
- Check 3 (Running Balance Continuity): 0 sequence breaks.
- Check 4 (Request-Ledger Association): All ledger entries reference `COMPLETED` requests.
- Check 5 (Trigger Immutability): `trg_inventory_transactions_immutable` is enabled.

### 7.2 Disaster Recovery Backup & Restore Drill
Run the complete end-to-end drill:
```bash
python scripts/backup_restore.py drill
```
Expected output:
- Dumps database to compressed archive.
- Restores cleanly into temporary drill database.
- Runs all 5 invariant checks.
- Cleans up temporary database and artifacts.
- Exits with returncode 0 (`[PASS] BACKUP & RESTORE DRILL COMPLETED SUCCESSFULLY`).


