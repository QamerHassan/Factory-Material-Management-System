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

test.describe('Items 7 & 10: FEFO Reservation, Gate Pass & Out Completion Flows', () => {
  let adminToken: string;
  let employeeToken: string;
  let checkerToken: string;
  let managerToken: string;
  let gateToken: string;

  test.beforeAll(async () => {
    // Safety guard
    const healthRes = await fetch(`http://localhost:${TEST_BACKEND_PORT}/health/db`);
    if (healthRes.ok) {
      const healthJson = await healthRes.json();
      if (healthJson.database && healthJson.database !== 'FactoryManagementSystem_Test') {
        throw new Error(`SAFETY GUARD: Playwright must ONLY run against 'FactoryManagementSystem_Test'!`);
      }
    }

    adminToken = await loginApi('Admin', '5121472');
    employeeToken = await loginApi('Employee', 'Employee123!');
    checkerToken = await loginApi('Checker', 'Checker123!');
    managerToken = await loginApi('Manager', 'Manager123!');
    gateToken = await loginApi('Gate', 'Gate123!');
  });

  test('Item7_And_Item10_ApproveOut_SeeReservedChange_AllocatedBatchesOnGatePass_ReachesCompleted', async ({ page }) => {
    test.setTimeout(90000);
    // 1. Setup isolated material with available stock
    const catRes = await fetch(`${API_BASE}/categories`, { headers: { Authorization: `Bearer ${adminToken}` } });
    const catJson = await catRes.json();
    const catId = (catJson.data?.items || catJson.data)[0].id;

    const unitRes = await fetch(`${API_BASE}/units`, { headers: { Authorization: `Bearer ${adminToken}` } });
    const unitJson = await unitRes.json();
    const unitId = (unitJson.data?.items || unitJson.data)[0].id;

    const locRes = await fetch(`${API_BASE}/storage-locations`, { headers: { Authorization: `Bearer ${adminToken}` } });
    const locJson = await locRes.json();
    const locId = (locJson.data?.items || locJson.data)[0].id;

    const matCode = `PW-FEFO-${Date.now().toString().slice(-6)}`;
    const createMatRes = await fetch(`${API_BASE}/materials`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${adminToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({
        materialCode: matCode,
        name: `Playwright FEFO Mat ${matCode}`,
        categoryId: catId,
        unitId: unitId,
        minimumStock: 10,
        isPerishable: false,
        storageType: 'AMBIENT',
      }),
    });
    expect(createMatRes.ok).toBeTruthy();
    const matData = (await createMatRes.json()).data;
    const matId = matData.id;

    // Receive 50 units IN via Gate flow so legitimate ledger transactions exist
    const vehRes = await fetch(`${API_BASE}/vehicles?pageSize=1`, { headers: { Authorization: `Bearer ${adminToken}` } });
    const vehId = (await vehRes.json()).data.items[0].id;
    const drvRes = await fetch(`${API_BASE}/drivers?pageSize=1`, { headers: { Authorization: `Bearer ${adminToken}` } });
    const drvId = (await drvRes.json()).data.items[0].id;
    const supRes = await fetch(`${API_BASE}/suppliers?pageSize=1`, { headers: { Authorization: `Bearer ${adminToken}` } });
    const supId = (await supRes.json()).data.items[0].id;

    // Create IN request
    const inCreateRes = await fetch(`${API_BASE}/requests`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${employeeToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({
        requestType: 'IN',
        supplierId: supId,
        vehicleId: vehId,
        driverId: drvId,
        reason: 'Initial stock receipt',
        items: [{ materialId: matId, requestedQuantity: 50 }],
      }),
    });
    expect(inCreateRes.ok).toBeTruthy();
    const inReq = (await inCreateRes.json()).data;

    // Submit -> Check -> Approve IN
    await fetch(`${API_BASE}/requests/${inReq.id}/submit`, { method: 'POST', headers: { Authorization: `Bearer ${employeeToken}` } });
    await fetch(`${API_BASE}/checks/${inReq.id}`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${checkerToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({
        result: 'ACCEPTED',
        remarks: 'Check ok',
        items: [{ requestItemId: inReq.items[0].id, actualQuantity: 50, packagingIntact: true }],
      }),
    });
    const inReqPreApprove = await (await fetch(`${API_BASE}/requests/${inReq.id}`, { headers: { Authorization: `Bearer ${managerToken}` } })).json();
    await fetch(`${API_BASE}/approvals/${inReq.id}/decide`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${managerToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ action: 'APPROVED', remarks: 'Approve IN', rowVersion: inReqPreApprove.data.rowVersion }),
    });

    const inReqReady = await (await fetch(`${API_BASE}/requests/${inReq.id}`, { headers: { Authorization: `Bearer ${gateToken}` } })).json();
    const batchNo = `BATCH-PW-${Date.now().toString().slice(-6)}`;
    await fetch(`${API_BASE}/gate/confirm`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${gateToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({
        requestNo: inReqReady.data.requestNo,
        rowVersion: inReqReady.data.rowVersion,
        scanMethod: 'QR',
        items: [{ requestItemId: inReq.items[0].id, confirmedQuantity: 50, batchNo, storageLocationId: locId }],
      }),
    });

    // 2. Create OUT request for 20 units
    const outCreateRes = await fetch(`${API_BASE}/requests`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${employeeToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({
        requestType: 'OUT',
        destination: 'Branch Bakery #1',
        vehicleId: vehId,
        driverId: drvId,
        reason: 'Daily production dispatch',
        items: [{ materialId: matId, requestedQuantity: 20 }],
      }),
    });
    expect(outCreateRes.ok).toBeTruthy();
    const outReq = (await outCreateRes.json()).data;
    await fetch(`${API_BASE}/requests/${outReq.id}/submit`, { method: 'POST', headers: { Authorization: `Bearer ${employeeToken}` } });
    await fetch(`${API_BASE}/checks/${outReq.id}`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${checkerToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({
        result: 'ACCEPTED',
        remarks: 'Physical check ok',
        items: [{ requestItemId: outReq.items[0].id, actualQuantity: 20, packagingIntact: true }],
      }),
    });

    // 3. Authenticate UI as Manager and visit /manager/inventory
    await page.goto('/login');
    await page.fill('#login-username', 'manager');
    await page.fill('#login-password', 'Manager123!');
    await page.click('#login-submit-btn');
    await page.waitForURL('**/manager**');

    await page.goto('/manager/inventory');
    await page.waitForLoadState('networkidle');

    // Search for our isolated material
    const searchInput = page.locator('input[placeholder*="Search"]');
    await searchInput.fill(matCode);
    await page.waitForTimeout(500);

    const rowBefore = page.locator('tr', { hasText: matCode });
    await expect(rowBefore).toBeVisible();

    // Verify On Hand = 50, Reserved = 0, Available = 50 before approval
    await expect(rowBefore).toContainText('50.000');
    await expect(rowBefore).toContainText('0.000');

    // 4. Approve the OUT request via API
    const outReqBeforeApprove = await (await fetch(`${API_BASE}/requests/${outReq.id}`, { headers: { Authorization: `Bearer ${managerToken}` } })).json();
    const approveOutRes = await fetch(`${API_BASE}/approvals/${outReq.id}/decide`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${managerToken}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ action: 'APPROVED', remarks: 'Approve OUT dispatch', rowVersion: outReqBeforeApprove.data.rowVersion }),
    });
    expect(approveOutRes.ok).toBeTruthy();

    // 5. Reload /manager/inventory and see Reserved = 20, Available = 30
    await page.reload();
    await page.waitForLoadState('networkidle');
    await searchInput.fill(matCode);
    await page.waitForTimeout(500);

    const rowAfter = page.locator('tr', { hasText: matCode });
    await expect(rowAfter).toBeVisible();
    // Reserved should show 20.000, Available should show 30.000
    await expect(rowAfter).toContainText('20.000');
    await expect(rowAfter).toContainText('30.000');

    // 6. Navigate to /gate as Gate Operator and look up the request
    await page.goto('/login');
    await page.fill('#login-username', 'gate');
    await page.fill('#login-password', 'Gate123!');
    await page.click('#login-submit-btn');
    await page.waitForURL('**/gate**');

    // Look up the approved OUT request
    const lookupInput = page.locator('input[placeholder*="REQUEST NUMBER"]');
    await lookupInput.fill(outReq.requestNo);
    await page.click('button:has-text("Verify Request")');
    await page.waitForTimeout(1000);

    // Verify gate pass renders FEFO allocated batches chip
    const allocatedChips = page.locator('[data-testid="allocated-batch-chip"]');
    await expect(allocatedChips).toBeVisible();
    await expect(allocatedChips).toContainText(batchNo);
    await expect(allocatedChips).toContainText('Qty: 20.000');

    // 7. Complete Gate confirmation and verify request reaches COMPLETED (Item 10)
    const confirmBtn = page.locator('button:has-text("Confirm Outward Dispatch Passage")');
    await expect(confirmBtn).toBeEnabled();
    await confirmBtn.click();
    await page.waitForTimeout(1000);

    // Verify completion status in UI and via API
    await expect(page.locator('text=Status: COMPLETED')).toBeVisible({ timeout: 10000 });
    await expect(page.locator('text=ALREADY_COMPLETED')).toBeVisible();

    const checkReqRes = await fetch(`${API_BASE}/requests/${outReq.id}`, {
      headers: { Authorization: `Bearer ${managerToken}` },
    });
    const checkReqJson = await checkReqRes.json();
    expect(checkReqJson.data.status).toBe('COMPLETED');
  });
});
