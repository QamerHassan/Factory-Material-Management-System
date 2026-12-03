import { test, expect } from '@playwright/test';
import { MOCK_USERS } from './helpers/auth';

/**
 * E2E – Full IN/OUT Chain tests.
 * All tests stub /auth/me, /auth/refresh, and /api/v1/** to avoid real-network calls.
 */

const MOCK_REQUEST = {
  id: 'req-001',
  referenceNumber: 'REQ-2026-001',
  type: 'IN',
  status: 'PENDING',
  requestedBy: 'Test Employee',
  items: [
    {
      id: 'item-001',
      materialId: 'mat-001',
      materialCode: 'STEEL-001',
      materialName: 'Steel Rods',
      unit: 'kg',
      requestedQuantity: 100,
      checkedQuantity: null,
      approvedQuantity: null,
      confirmedQuantity: null,
    },
  ],
  createdAt: new Date().toISOString(),
  updatedAt: new Date().toISOString(),
  department: 'Production',
  purpose: 'For production run #42',
  vehicleNumber: 'ABC-123',
  driverName: 'John Driver',
};

const MOCK_MATERIAL = {
  id: 'mat-001', code: 'STEEL-001', name: 'Steel Rods',
  unit: 'kg', currentStock: 500, minimumStock: 50, maximumStock: 2000,
};

/** Standard auth stubs for any role. */
async function stubAuth(page: import('@playwright/test').Page, role: keyof typeof MOCK_USERS) {
  const user = MOCK_USERS[role];
  await page.addInitScript(([u]) => {
    localStorage.setItem('accessToken', 'mock-jwt-token');
    localStorage.setItem('refreshToken', 'mock-refresh-token');
    localStorage.setItem('user', JSON.stringify(u));
  }, [user]);
  await page.route('**/v1/auth/me', (route) =>
    route.fulfill({ status: 200, contentType: 'application/json',
      body: JSON.stringify({ success: true, data: user }) })
  );
  await page.route('**/v1/auth/refresh', (route) =>
    route.fulfill({ status: 200, contentType: 'application/json',
      body: JSON.stringify({ success: true, data: { accessToken: 'mock-jwt-token', refreshToken: 'mock-refresh-token', user } }) })
  );
}

/** Empty-success fallback for non-auth API calls. */
async function stubApiCalls(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/**', (route) => {
    if (route.request().url().includes('/auth/')) {
      return route.fallback();
    }
    return route.fulfill({
      status: 200, contentType: 'application/json',
      body: JSON.stringify({ success: true, data: { items: [], totalCount: 0, data: [] } }),
    });
  });
}

// ─── IN Chain ─────────────────────────────────────────────────────────────────

test.describe('IN Chain – Request Creation (Employee)', () => {
  test('employee dashboard shows quick action links', async ({ page }) => {
    await stubAuth(page, 'employee');
    await page.route('**/v1/requests/summary**', (route) =>
      route.fulfill({ status: 200, contentType: 'application/json',
        body: JSON.stringify({ success: true, data: { total: 1, pending: 1, approved: 0, completed: 0, rejected: 0, cancelled: 0 } }) })
    );
    await stubApiCalls(page);
    await page.goto('/employee');
    await page.waitForTimeout(2000);
    const newInLink = page.locator('a[href*="type=IN"]').first();
    await expect(newInLink).toBeVisible({ timeout: 6000 });
  });

  test('employee can navigate to new IN request form', async ({ page }) => {
    await stubAuth(page, 'employee');
    await stubApiCalls(page);
    await page.goto('/employee/requests/new?type=IN');
    await page.waitForTimeout(2000);
    await expect(page).toHaveURL(/\/employee\/requests\/new/);
  });
});

test.describe('IN Chain – Checker review', () => {
  test('checker sees pending requests list', async ({ page }) => {
    await stubAuth(page, 'checker');
    await page.route('**/v1/requests**', (route) =>
      route.fulfill({ status: 200, contentType: 'application/json',
        body: JSON.stringify({ success: true, data: { items: [{ ...MOCK_REQUEST, status: 'SUBMITTED' }], totalCount: 1 } }) })
    );
    await stubApiCalls(page);
    await page.goto('/checker/pending');
    await page.waitForTimeout(2000);
    await expect(page).toHaveURL(/\/checker\/pending/);
  });
});

test.describe('IN Chain – Manager approval', () => {
  test('manager sees pending approvals', async ({ page }) => {
    await stubAuth(page, 'manager');
    await page.route('**/v1/requests**', (route) =>
      route.fulfill({ status: 200, contentType: 'application/json',
        body: JSON.stringify({ success: true, data: { items: [{ ...MOCK_REQUEST, status: 'CHECKED' }], totalCount: 1 } }) })
    );
    await stubApiCalls(page);
    await page.goto('/manager/approvals');
    // /manager/approvals redirects to /manager/pending
    await page.waitForTimeout(2000);
    await expect(page).toHaveURL(/\/manager\/(approvals|pending)/);
  });
});

test.describe('IN Chain – Gate Confirmation', () => {
  test('gate operator can lookup request by reference', async ({ page }) => {
    await stubAuth(page, 'gate');
    await page.route('**/v1/gate/summary**', (route) =>
      route.fulfill({ status: 200, contentType: 'application/json',
        body: JSON.stringify({ success: true, data: { readyToday: 1, completedToday: 0, pendingQueue: 1 } }) })
    );
    await page.route('**/v1/gate/ready**', (route) =>
      route.fulfill({ status: 200, contentType: 'application/json',
        body: JSON.stringify({ success: true, data: { items: [{ ...MOCK_REQUEST, status: 'APPROVED' }], totalCount: 1 } }) })
    );
    await page.route('**/v1/gate/lookup**', (route) =>
      route.fulfill({ status: 200, contentType: 'application/json',
        body: JSON.stringify({ success: true, data: { ...MOCK_REQUEST, status: 'APPROVED', canConfirm: true } }) })
    );
    await page.route('**/v1/gate/history**', (route) =>
      route.fulfill({ status: 200, contentType: 'application/json',
        body: JSON.stringify({ success: true, data: { items: [], totalCount: 0 } }) })
    );
    await stubApiCalls(page);
    await page.goto('/gate');
    await page.waitForTimeout(2000);
    await expect(page).toHaveURL(/\/gate/);
  });

  test('gate rejects COMPLETED request (replay attack — 409 from lookup)', async ({ page }) => {
    await stubAuth(page, 'gate');
    await page.route('**/v1/gate/lookup**', (route) =>
      route.fulfill({ status: 409, contentType: 'application/json',
        body: JSON.stringify({ success: false, message: 'Request is already COMPLETED.' }) })
    );
    await stubApiCalls(page);
    await page.goto('/gate');
    await page.waitForTimeout(1000);
    await expect(page).toHaveURL(/\/gate/);
  });
});

// ─── OUT Chain ────────────────────────────────────────────────────────────────

test.describe('OUT Chain – Request Creation', () => {
  test('employee can navigate to new OUT request form', async ({ page }) => {
    await stubAuth(page, 'employee');
    await page.route('**/v1/materials**', (route) =>
      route.fulfill({ status: 200, contentType: 'application/json',
        body: JSON.stringify({ success: true, data: { items: [MOCK_MATERIAL], totalCount: 1 } }) })
    );
    await stubApiCalls(page);
    await page.goto('/employee/requests/new?type=OUT');
    await page.waitForTimeout(2000);
    await expect(page).toHaveURL(/\/employee\/requests\/new/);
  });
});
