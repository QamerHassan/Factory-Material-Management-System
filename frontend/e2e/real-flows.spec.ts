import { test, expect } from '@playwright/test';

const TEST_BACKEND_PORT = process.env.TEST_BACKEND_PORT || '5100';
const API_BASE = `http://localhost:${TEST_BACKEND_PORT}/api/v1`;

async function loginApi(username: string, password: string): Promise<string> {
  const res = await fetch(`${API_BASE}/auth/login`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ usernameOrEmail: username, password }),
  });
  if (!res.ok) {
    throw new Error(`Login failed for ${username}: ${res.statusText}`);
  }
  const json = await res.json();
  return json.data.accessToken;
}

test.describe('Real End-to-End Business Flow Suite against PostgreSQL', () => {
  let adminToken: string;
  let employeeToken: string;
  let checkerToken: string;
  let managerToken: string;
  let gateToken: string;
  let testMaterialId: string;
  let testMaterialCode: string;
  let supplierId: string;
  let vehicleId: string;
  let driverId: string;

  test.beforeAll(async () => {
    // Safety guard: assert backend is running against FactoryManagementSystem_Test
    const healthRes = await fetch(`http://localhost:${TEST_BACKEND_PORT}/health/db`);
    if (healthRes.ok) {
      const healthJson = await healthRes.json();
      if (healthJson.database && healthJson.database !== 'FactoryManagementSystem_Test') {
        throw new Error(
          `SAFETY GUARD: Backend database is '${healthJson.database}'. Playwright must ONLY run against 'FactoryManagementSystem_Test'!`
        );
      }
    }

    adminToken = await loginApi('Admin', '5121472');
    employeeToken = await loginApi('Employee', 'Employee123!');
    checkerToken = await loginApi('Checker', 'Checker123!');
    managerToken = await loginApi('Manager', 'Manager123!');
    gateToken = await loginApi('Gate', 'Gate123!');

    // Fetch active non-perishable material
    const matRes = await fetch(`${API_BASE}/materials?isPerishable=false&pageSize=1`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    const matJson = await matRes.json();
    expect(matJson.data.items.length).toBeGreaterThan(0);
    testMaterialId = matJson.data.items[0].id;
    testMaterialCode = matJson.data.items[0].materialCode;

    // Fetch master references
    const supRes = await fetch(`${API_BASE}/suppliers?pageSize=1`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    const supJson = await supRes.json();
    supplierId = supJson.data.items[0].id;

    const vehRes = await fetch(`${API_BASE}/vehicles?pageSize=1`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    const vehJson = await vehRes.json();
    vehicleId = vehJson.data.items[0].id;

    const drvRes = await fetch(`${API_BASE}/drivers?pageSize=1`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    const drvJson = await drvRes.json();
    driverId = drvJson.data.items[0].id;
  });

  // 1. Full IN Chain
  test('1. Full IN chain: create -> submit -> check -> approve -> gate confirm -> assert stock increased & ledger row exists', async () => {
    // Baseline stock
    const stockBeforeRes = await fetch(`${API_BASE}/inventory/materials/${testMaterialId}`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    const stockBeforeJson = await stockBeforeRes.json();
    const stockBefore = Number(stockBeforeJson.data.quantityOnHand);

    // Create IN
    const qty = 25;
    const createRes = await fetch(`${API_BASE}/requests`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${employeeToken}`,
      },
      body: JSON.stringify({
        requestType: 'IN',
        supplierId: supplierId,
        vehicleId: vehicleId,
        driverId: driverId,
        destination: 'Receiving Warehouse 1',
        reason: 'Restocking manufacturing parts',
        items: [{ materialId: testMaterialId, requestedQuantity: qty, remarks: 'Pallet 1' }],
      }),
    });
    expect(createRes.status).toBe(201);
    const createJson = await createRes.json();
    const requestId = createJson.data.id;
    const requestNo = createJson.data.requestNo;
    const reqItem = createJson.data.items[0];
    let rowVersion = createJson.data.rowVersion;
    expect(createJson.data.status).toBe('DRAFT');

    // Submit
    const submitRes = await fetch(`${API_BASE}/requests/${requestId}/submit`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${employeeToken}` },
    });
    expect(submitRes.status).toBe(200);
    const submitJson = await submitRes.json();
    expect(submitJson.data.status).toBe('PENDING_CHECK');
    rowVersion = submitJson.data.rowVersion;

    // Check
    const checkRes = await fetch(`${API_BASE}/checks/${requestId}`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${checkerToken}`,
      },
      body: JSON.stringify({
        result: 'ACCEPTED',
        remarks: 'Physical inspection intact',
        items: [{ requestItemId: reqItem.id, actualQuantity: qty, remarks: 'Verified OK' }],
      }),
    });
    expect(checkRes.status).toBe(200);
    const checkJson = await checkRes.json();
    expect(checkJson.data.status).toBe('PENDING_APPROVAL');
    rowVersion = checkJson.data.rowVersion;

    // Approve
    const approveRes = await fetch(`${API_BASE}/approvals/${requestId}/decide`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${managerToken}`,
      },
      body: JSON.stringify({
        action: 'APPROVED',
        remarks: 'Purchase verified by department head',
        rowVersion: rowVersion,
      }),
    });
    expect(approveRes.status).toBe(200);
    const approveJson = await approveRes.json();
    expect(approveJson.data.status).toBe('READY_FOR_GATE');
    rowVersion = approveJson.data.rowVersion;

    // Gate Confirm IN — use remarks since vehicle/driver may differ from seeded data
    const gateRes = await fetch(`${API_BASE}/gate/confirm`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${gateToken}`,
      },
      body: JSON.stringify({
        requestNo: requestNo,
        rowVersion: rowVersion,
        scanMethod: 'QR',
        remarks: 'Cleared through North Gate',
        items: [{ requestItemId: reqItem.id, confirmedQuantity: qty }],
      }),
    });
    expect(gateRes.status).toBe(200);
    const gateJson = await gateRes.json();
    expect(gateJson.data.status).toBe('COMPLETED');

    // Assert Stock Increased
    const stockAfterRes = await fetch(`${API_BASE}/inventory/materials/${testMaterialId}`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    const stockAfterJson = await stockAfterRes.json();
    const stockAfter = Number(stockAfterJson.data.quantityOnHand);
    expect(stockAfter).toBe(stockBefore + qty);

    // Assert Ledger Row — ledger endpoint returns data.rows (not data.transactions)
    const ledgerRes = await fetch(`${API_BASE}/inventory/materials/${testMaterialId}/ledger?pageSize=10`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    const ledgerJson = await ledgerRes.json();
    const matchingTx = ledgerJson.data.rows.find((tx: any) => tx.requestId === requestId);
    expect(matchingTx).toBeDefined();
    expect(matchingTx.transactionType).toBe('IN');
    expect(Number(matchingTx.quantity)).toBe(qty);
  });

  // 2. Full OUT Chain
  test('2. Full OUT chain: create -> submit -> check -> approve -> gate confirm -> assert stock decreased', async () => {
    const stockBeforeRes = await fetch(`${API_BASE}/inventory/materials/${testMaterialId}`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    const stockBeforeJson = await stockBeforeRes.json();
    const stockBefore = Number(stockBeforeJson.data.quantityOnHand);

    const outQty = 10;
    // Create OUT
    const createRes = await fetch(`${API_BASE}/requests`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${employeeToken}`,
      },
      body: JSON.stringify({
        requestType: 'OUT',
        destination: 'Assembly Line B',
        vehicleId: vehicleId,
        driverId: driverId,
        reason: 'Daily manufacturing dispatch',
        items: [{ materialId: testMaterialId, requestedQuantity: outQty }],
      }),
    });
    expect(createRes.status).toBe(201);
    const createJson = await createRes.json();
    const requestId = createJson.data.id;
    const requestNo = createJson.data.requestNo;
    const reqItem = createJson.data.items[0];
    let rowVersion = createJson.data.rowVersion;

    // Submit
    const submitRes = await fetch(`${API_BASE}/requests/${requestId}/submit`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${employeeToken}` },
    });
    expect(submitRes.status).toBe(200);
    const submitJson = await submitRes.json();
    rowVersion = submitJson.data.rowVersion;

    // Check
    const checkRes = await fetch(`${API_BASE}/checks/${requestId}`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${checkerToken}`,
      },
      body: JSON.stringify({
        result: 'ACCEPTED',
        remarks: 'Physical packaging verified',
        items: [{ requestItemId: reqItem.id, actualQuantity: outQty }],
      }),
    });
    expect(checkRes.status).toBe(200);
    const checkJson = await checkRes.json();
    rowVersion = checkJson.data.rowVersion;

    // Approve
    const approveRes = await fetch(`${API_BASE}/approvals/${requestId}/decide`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${managerToken}`,
      },
      body: JSON.stringify({
        action: 'APPROVED',
        remarks: 'Authorized for production dispatch',
        rowVersion: rowVersion,
      }),
    });
    expect(approveRes.status).toBe(200);
    const approveJson = await approveRes.json();
    rowVersion = approveJson.data.rowVersion;

    // Gate Confirm OUT — omit vehicleNumber/driverName to avoid mismatch remarks requirement
    const gateRes = await fetch(`${API_BASE}/gate/confirm`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${gateToken}`,
      },
      body: JSON.stringify({
        requestNo: requestNo,
        rowVersion: rowVersion,
        scanMethod: 'MANUAL',
        remarks: 'Gate exit confirmed',
        items: [{ requestItemId: reqItem.id, confirmedQuantity: outQty }],
      }),
    });
    expect(gateRes.status).toBe(200);

    // Verify Stock Decreased
    const stockAfterRes = await fetch(`${API_BASE}/inventory/materials/${testMaterialId}`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    const stockAfterJson = await stockAfterRes.json();
    const stockAfter = Number(stockAfterJson.data.quantityOnHand);
    expect(stockAfter).toBe(stockBefore - outQty);
  });

  // 3. OUT with insufficient stock blocked at APPROVAL (FEFO allocation at approval time)
  test('3. OUT with insufficient stock is blocked at approval (FEFO enforced)', async () => {
    const stockRes = await fetch(`${API_BASE}/inventory/materials/${testMaterialId}`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    const stockJson = await stockRes.json();
    const currentStock = Number(stockJson.data.quantityOnHand);
    const excessiveQty = currentStock + 500; // More than available stock, under 999,999 validation limit

    // Create OUT for more than stock
    const createRes = await fetch(`${API_BASE}/requests`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${employeeToken}`,
      },
      body: JSON.stringify({
        requestType: 'OUT',
        destination: 'Emergency Vault',
        vehicleId: vehicleId,
        driverId: driverId,
        reason: 'Oversized demand test',
        items: [{ materialId: testMaterialId, requestedQuantity: excessiveQty }],
      }),
    });
    expect(createRes.status).toBe(201);
    const createJson = await createRes.json();
    const requestId = createJson.data.id;
    const reqItem = createJson.data.items[0];

    const submitRes = await fetch(`${API_BASE}/requests/${requestId}/submit`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${employeeToken}` },
    });
    expect(submitRes.status).toBe(200);

    const checkRes = await fetch(`${API_BASE}/checks/${requestId}`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${checkerToken}`,
      },
      body: JSON.stringify({
        result: 'ACCEPTED',
        items: [{ requestItemId: reqItem.id, actualQuantity: excessiveQty }],
      }),
    });
    expect(checkRes.status).toBe(200);
    const checkJson = await checkRes.json();

    const approveRes = await fetch(`${API_BASE}/approvals/${requestId}/decide`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${managerToken}`,
      },
      body: JSON.stringify({ action: 'APPROVED', rowVersion: checkJson.data.rowVersion }),
    });
    // FEFO allocation runs at approval time — insufficient stock must block here with 409.
    // No state change, no reservation created; request stays in PENDING_APPROVAL.
    expect(approveRes.status).toBe(409);
    const approveErr = await approveRes.json();
    expect(approveErr.message).toMatch(/INSUFFICIENT_STOCK|insufficient|stock/i);

    // Confirm the request was NOT advanced — it must still be in PENDING_APPROVAL.
    const statusRes = await fetch(`${API_BASE}/requests/${requestId}`, {
      headers: { Authorization: `Bearer ${managerToken}` },
    });
    const statusJson = await statusRes.json();
    expect(statusJson.data.status).toBe('PENDING_APPROVAL');
  });

  // 4. Rejected Check
  test('4. Rejected check moves status to REJECTED_CHECK', async () => {
    const createRes = await fetch(`${API_BASE}/requests`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${employeeToken}`,
      },
      body: JSON.stringify({
        requestType: 'IN',
        supplierId: supplierId,
        vehicleId: vehicleId,
        driverId: driverId,
        destination: 'Dock 2',
        reason: 'Damaged shipment test',
        items: [{ materialId: testMaterialId, requestedQuantity: 5 }],
      }),
    });
    const createJson = await createRes.json();
    const requestId = createJson.data.id;
    const reqItem = createJson.data.items[0];

    await fetch(`${API_BASE}/requests/${requestId}/submit`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${employeeToken}` },
    });

    const checkRes = await fetch(`${API_BASE}/checks/${requestId}`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${checkerToken}`,
      },
      body: JSON.stringify({
        result: 'REJECTED',
        remarks: 'Water damage detected on packaging',
        items: [{ requestItemId: reqItem.id, actualQuantity: 0 }],
      }),
    });
    expect(checkRes.status).toBe(200);
    const checkJson = await checkRes.json();
    expect(checkJson.data.status).toBe('REJECTED_CHECK');
  });

  // 5. Rejected Approval
  test('5. Rejected approval moves status to REJECTED_APPROVAL', async () => {
    const createRes = await fetch(`${API_BASE}/requests`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${employeeToken}`,
      },
      body: JSON.stringify({
        requestType: 'IN',
        supplierId: supplierId,
        vehicleId: vehicleId,
        driverId: driverId,
        destination: 'Dock 3',
        reason: 'Budget overrun test',
        items: [{ materialId: testMaterialId, requestedQuantity: 10 }],
      }),
    });
    const createJson = await createRes.json();
    const requestId = createJson.data.id;
    const reqItem = createJson.data.items[0];

    await fetch(`${API_BASE}/requests/${requestId}/submit`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${employeeToken}` },
    });

    const checkRes = await fetch(`${API_BASE}/checks/${requestId}`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${checkerToken}`,
      },
      body: JSON.stringify({
        result: 'ACCEPTED',
        items: [{ requestItemId: reqItem.id, actualQuantity: 10 }],
      }),
    });
    const checkJson = await checkRes.json();

    const approveRes = await fetch(`${API_BASE}/approvals/${requestId}/decide`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${managerToken}`,
      },
      body: JSON.stringify({
        action: 'REJECTED',
        remarks: 'Quarterly budget ceiling reached for this project',
        rowVersion: checkJson.data.rowVersion,
      }),
    });
    expect(approveRes.status).toBe(200);
    const approveJson = await approveRes.json();
    expect(approveJson.data.status).toBe('REJECTED_APPROVAL');
  });

  // 6. Cancelled Request
  test('6. Cancelled request moves draft/pending to CANCELLED', async () => {
    const createRes = await fetch(`${API_BASE}/requests`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${employeeToken}`,
      },
      body: JSON.stringify({
        requestType: 'IN',
        destination: 'Staging Area',
        reason: 'Order placed by mistake',
        items: [{ materialId: testMaterialId, requestedQuantity: 1 }],
      }),
    });
    const createJson = await createRes.json();
    const requestId = createJson.data.id;

    const cancelRes = await fetch(`${API_BASE}/requests/${requestId}/cancel`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${employeeToken}`,
      },
      body: JSON.stringify({ reason: 'Duplicate order initiated in error' }),
    });
    expect(cancelRes.status).toBe(200);
    const cancelJson = await cancelRes.json();
    expect(cancelJson.data.status).toBe('CANCELLED');
  });

  // 7. QR and Manual Lookup
  test('7. QR image fetch and manual gate lookup by Request Number', async () => {
    const createRes = await fetch(`${API_BASE}/requests`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${employeeToken}`,
      },
      body: JSON.stringify({
        requestType: 'IN',
        supplierId: supplierId,
        vehicleId: vehicleId,
        driverId: driverId,
        destination: 'Gate Entry 4',
        reason: 'QR lookup validation test',
        items: [{ materialId: testMaterialId, requestedQuantity: 12 }],
      }),
    });
    const createJson = await createRes.json();
    const requestId = createJson.data.id;
    const requestNo = createJson.data.requestNo;
    const reqItem = createJson.data.items[0];

    await fetch(`${API_BASE}/requests/${requestId}/submit`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${employeeToken}` },
    });

    const checkRes = await fetch(`${API_BASE}/checks/${requestId}`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${checkerToken}`,
      },
      body: JSON.stringify({
        result: 'ACCEPTED',
        items: [{ requestItemId: reqItem.id, actualQuantity: 12 }],
      }),
    });
    const checkJson = await checkRes.json();

    await fetch(`${API_BASE}/approvals/${requestId}/decide`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${managerToken}`,
      },
      body: JSON.stringify({ action: 'APPROVED', rowVersion: checkJson.data.rowVersion }),
    });

    // 1. Fetch QR Image PNG
    const qrRes = await fetch(`${API_BASE}/requests/${requestId}/qr`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    expect(qrRes.status).toBe(200);
    expect(qrRes.headers.get('content-type')).toContain('image/png');
    const qrBuffer = await qrRes.arrayBuffer();
    expect(qrBuffer.byteLength).toBeGreaterThan(100);

    // 2. Gate operator manual lookup by request_no
    const lookupRes = await fetch(`${API_BASE}/gate/lookup/${requestNo}`, {
      headers: { Authorization: `Bearer ${gateToken}` },
    });
    expect(lookupRes.status).toBe(200);
    const lookupJson = await lookupRes.json();
    expect(lookupJson.data.requestNo).toBe(requestNo);
    expect(lookupJson.data.status).toBe('READY_FOR_GATE');
    expect(lookupJson.data.items.length).toBe(1);
    expect(Number(lookupJson.data.items[0].requestedQuantity)).toBe(12);
  });

  // 8. CSV Download with Content Check
  test('8. CSV export for requests and stock with header and content verification', async () => {
    // Requests CSV
    const reqCsvRes = await fetch(`${API_BASE}/reports/requests/export`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    expect(reqCsvRes.status).toBe(200);
    expect(reqCsvRes.headers.get('content-type')).toContain('text/csv');
    const reqCsvText = await reqCsvRes.text();
    const reqLines = reqCsvText.trim().split(/\r?\n/);
    expect(reqLines.length).toBeGreaterThan(1);
    expect(reqLines[0]).toBe('RequestNo,Type,Status,RequestedBy,MaterialName,RequestedQty,ActualQty,ConfirmedQty,RequestedAt,CompletedAt');

    // Stock CSV
    const stockCsvRes = await fetch(`${API_BASE}/reports/stock/export`, {
      headers: { Authorization: `Bearer ${adminToken}` },
    });
    expect(stockCsvRes.status).toBe(200);
    expect(stockCsvRes.headers.get('content-type')).toContain('text/csv');
    const stockCsvText = await stockCsvRes.text();
    const stockLines = stockCsvText.trim().split(/\r?\n/);
    expect(stockLines.length).toBeGreaterThan(1);
    expect(stockLines[0]).toBe('MaterialCode,MaterialName,Category,CurrentStock,Unit,MinStock,MaxStock,Status,LastMovement');
    expect(stockCsvText).toContain(testMaterialCode);
  });
});
