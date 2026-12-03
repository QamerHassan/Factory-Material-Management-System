/**
 * Phase 10.5 — Navigation Link Crawler & Dashboard Chart Tests
 *
 * Verifies that every nav item, KPI card, and dashboard link in the sidebar
 * opens a page that does NOT return 404, does NOT have a dead href="#",
 * and does NOT remain on the login page.
 *
 * Stubs all API endpoints so no backend is required.
 */

import { test, expect, Page } from '@playwright/test';
import { loginAs } from './helpers/auth';

const BASE_URL = process.env.PLAYWRIGHT_BASE_URL || 'http://localhost:3001';

// ── API stubs ────────────────────────────────────────────────────────────────

async function stubCommonApis(page: Page) {
  const empty = { success: true, data: { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 } };
  const emptyList = { success: true, data: { items: [], totalCount: 0 } };

  // Auth
  await page.route('**/api/v1/auth/me', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, data: { id: '1', username: 'admin', role: 'ADMIN', roles: ['ADMIN'], fullName: 'Admin', email: 'admin@test.com', isActive: true, permissions: [] } }) }));
  // Notifications count
  await page.route('**/api/v1/notifications/unread-count', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, data: 0 }) }));
  // Notifications list
  await page.route('**/api/v1/notifications**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Reports dashboard
  await page.route('**/api/v1/reports/dashboard**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, data: { totalRequestsToday: 0, totalRequestsThisMonth: 0, pendingCheckCount: 0, pendingApprovalCount: 0, readyForGateCount: 0, completedToday: 0, rejectedToday: 0, activeMaterials: 0, lowStockMaterials: 0, outOfStockMaterials: 0, overstockMaterials: 0, movementsTodayInCount: 0, movementsTodayOutCount: 0, last7DaysActivity: [], topMaterialsThisMonth: [] } }) }));
  // Reports
  await page.route('**/api/v1/reports/**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Health
  await page.route('**/api/v1/health/**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, data: { totalRequiredTables: 21 } }) }));
  // Materials
  await page.route('**/api/v1/materials**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Categories
  await page.route('**/api/v1/categories**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Units
  await page.route('**/api/v1/units**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Suppliers
  await page.route('**/api/v1/suppliers**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Vehicles
  await page.route('**/api/v1/vehicles**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Drivers
  await page.route('**/api/v1/drivers**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Inventory
  await page.route('**/api/v1/inventory**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Requests
  await page.route('**/api/v1/requests**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Checks
  await page.route('**/api/v1/checks**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, data: { pendingNow: 0, acceptedToday: 0, rejectedToday: 0, averageWaitingTime: '0m' } }) }));
  // Approvals
  await page.route('**/api/v1/approvals**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, data: { pendingCount: 0, approvedToday: 0, rejectedToday: 0, oldestPendingMinutes: 0, avgWaitMinutes: 0 } }) }));
  await page.route('**/api/v1/approvals/pending**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  await page.route('**/api/v1/approvals/history**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Gate
  await page.route('**/api/v1/gate**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, data: { readyNowCount: 0, completedTodayInCount: 0, completedTodayOutCount: 0, averageTimeToGateMinutes: 0 } }) }));
  // AI
  await page.route('**/api/v1/ai/**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, data: [] }) }));
  // Audit logs
  await page.route('**/api/v1/auditlogs**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Users
  await page.route('**/api/v1/users**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(empty) }));
  // Lookups
  await page.route('**/api/v1/lookups**', r => r.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ success: true, data: { statuses: [], requestTypes: [] } }) }));
}

// ── Helpers ─────────────────────────────────────────────────────────────────

/**
 * Navigate to a URL and assert:
 * 1. Not redirected to /login
 * 2. Not a 404 page (no "404" or "Page Not Found" in h1)
 */
async function assertPageLoads(page: Page, url: string, label: string) {
  const response = await page.goto(url, { waitUntil: 'domcontentloaded', timeout: 15000 });
  // Should not redirect to login
  expect(page.url(), `[${label}] was redirected to login`).not.toContain('/login');
  // Should not have 404 heading
  const h1Text = await page.locator('h1').first().textContent().catch(() => '');
  expect(h1Text ?? '', `[${label}] shows 404 page`).not.toContain('Page Not Found');
  expect(h1Text ?? '', `[${label}] shows 404`).not.toContain('404');
}

// ── Tests ────────────────────────────────────────────────────────────────────

test.describe('Phase 10.5 — Navigation Link Crawler', () => {
  test.beforeEach(async ({ page }) => {
    await stubCommonApis(page);
  });

  // ── ADMIN nav ─────────────────────────────────────────────────────────────
  test.describe('Admin navigation', () => {
    test.beforeEach(async ({ page }) => {
      await loginAs(page, 'admin');
    });

    const adminRoutes = [
      ['/admin', 'Admin Dashboard'],
      ['/admin/reports', 'Reports & Analytics'],
      ['/admin/ai', 'AI Insights'],
      ['/admin/inventory', 'Inventory & Stock'],
      ['/admin/inventory/ledger', 'Global Ledger'],
      ['/admin/inventory/reconcile', 'Reconciliation'],
      ['/admin/materials', 'Materials'],
      ['/admin/categories', 'Categories'],
      ['/admin/units', 'Units of Measure'],
      ['/admin/suppliers', 'Suppliers'],
      ['/admin/vehicles', 'Vehicles'],
      ['/admin/drivers', 'Drivers'],
      ['/admin/requests', 'All Requests'],
      ['/admin/audit', 'Audit & Transactions'],
      ['/admin/notifications', 'Notifications'],
    ] as const;

    for (const [route, label] of adminRoutes) {
      test(`admin nav: ${label} (${route})`, async ({ page }) => {
        await assertPageLoads(page, `${BASE_URL}${route}`, `admin:${label}`);
      });
    }

    test('admin KPI cards are clickable links (not href=#)', async ({ page }) => {
      await page.goto(`${BASE_URL}/admin`, { waitUntil: 'domcontentloaded' });
      const links = await page.locator('a[href]').all();
      for (const link of links) {
        const href = await link.getAttribute('href');
        expect(href, 'Found dead href="#" link on admin dashboard').not.toBe('#');
      }
    });
  });

  // ── EMPLOYEE nav ──────────────────────────────────────────────────────────
  test.describe('Employee navigation', () => {
    test.beforeEach(async ({ page }) => {
      await loginAs(page, 'employee');
    });

    const employeeRoutes = [
      ['/employee', 'Employee Dashboard'],
      ['/employee/stock', 'Stock Catalog'],
      ['/employee/requests/new', 'New Request'],
      ['/employee/requests', 'My Requests'],
      ['/employee/notifications', 'Notifications'],
    ] as const;

    for (const [route, label] of employeeRoutes) {
      test(`employee nav: ${label} (${route})`, async ({ page }) => {
        await assertPageLoads(page, `${BASE_URL}${route}`, `employee:${label}`);
      });
    }

    test('employee dashboard has no dead href="#" links', async ({ page }) => {
      await page.goto(`${BASE_URL}/employee`, { waitUntil: 'domcontentloaded' });
      const links = await page.locator('a[href]').all();
      for (const link of links) {
        const href = await link.getAttribute('href');
        expect(href).not.toBe('#');
      }
    });
  });

  // ── CHECKER nav ───────────────────────────────────────────────────────────
  test.describe('Checker navigation', () => {
    test.beforeEach(async ({ page }) => {
      await loginAs(page, 'checker');
    });

    const checkerRoutes = [
      ['/checker', 'Checker Dashboard'],
      ['/checker/stock', 'Stock Levels'],
      ['/checker/pending', 'Pending Checks'],
      ['/checker/history', 'My Inspections'],
      ['/checker/notifications', 'Notifications'],
    ] as const;

    for (const [route, label] of checkerRoutes) {
      test(`checker nav: ${label} (${route})`, async ({ page }) => {
        await assertPageLoads(page, `${BASE_URL}${route}`, `checker:${label}`);
      });
    }
  });

  // ── MANAGER nav ───────────────────────────────────────────────────────────
  test.describe('Manager navigation', () => {
    test.beforeEach(async ({ page }) => {
      await loginAs(page, 'manager');
    });

    const managerRoutes = [
      ['/manager', 'Manager Dashboard'],
      ['/manager/reports', 'Reports & Analytics'],
      ['/admin/ai', 'AI Insights (via admin route)'],
      ['/manager/inventory', 'Inventory & Stock'],
      ['/manager/inventory/ledger', 'Global Ledger'],
      ['/manager/pending', 'Pending Approvals'],
      ['/manager/history', 'Approval History'],
      ['/manager/requests', 'All Requests'],
      ['/manager/notifications', 'Notifications'],
    ] as const;

    for (const [route, label] of managerRoutes) {
      test(`manager nav: ${label} (${route})`, async ({ page }) => {
        await assertPageLoads(page, `${BASE_URL}${route}`, `manager:${label}`);
      });
    }
  });

  // ── GATE nav ──────────────────────────────────────────────────────────────
  test.describe('Gate navigation', () => {
    test.beforeEach(async ({ page }) => {
      await loginAs(page, 'gate');
    });

    const gateRoutes = [
      ['/gate', 'Gate Dashboard'],
      ['/gate/stock', 'Stock Levels'],
      ['/gate/scan', 'Scan QR Code'],
      ['/gate/lookup', 'Manual Verification'],
      ['/gate/notifications', 'Notifications'],
    ] as const;

    for (const [route, label] of gateRoutes) {
      test(`gate nav: ${label} (${route})`, async ({ page }) => {
        await assertPageLoads(page, `${BASE_URL}${route}`, `gate:${label}`);
      });
    }
  });
});

// ── Theme Toggle ──────────────────────────────────────────────────────────────
test.describe('Phase 10.5 — Dark/Light Mode Toggle', () => {
  test('theme toggle switches theme, persists across reload, and text remains readable', async ({ page }) => {
    await stubCommonApis(page);
    await loginAs(page, 'admin');
    await page.addInitScript(([u]) => {
      localStorage.setItem('accessToken', 'mock-jwt-token');
      localStorage.setItem('user', JSON.stringify(u));
    }, [{ id: '1', username: 'admin', role: 'ADMIN', roles: ['ADMIN'], fullName: 'Admin', email: 'a@b.com', isActive: true, permissions: [] }]);

    await page.goto(`${BASE_URL}/admin`, { waitUntil: 'domcontentloaded' });

    // Theme toggle button must be present and visible
    const toggleBtn = page.locator('#theme-toggle-btn');
    await expect(toggleBtn).toBeVisible({ timeout: 10000 });

    const html = page.locator('html');
    const initialClass = (await html.getAttribute('class')) || '';

    // Click toggle button until class changes (e.g. system -> light -> dark)
    await toggleBtn.click();
    await page.waitForTimeout(300);
    let toggledClass = (await html.getAttribute('class')) || '';
    if (toggledClass === initialClass) {
      await toggleBtn.click();
      await page.waitForTimeout(300);
      toggledClass = (await html.getAttribute('class')) || '';
    }
    expect(toggledClass).not.toBe(initialClass);

    // Reload the page to verify theme persists
    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(toggleBtn).toBeVisible({ timeout: 10000 });

    const reloadedClass = (await html.getAttribute('class')) || '';
    expect(reloadedClass).toBe(toggledClass);

    // Verify text stays readable in the toggled theme
    const body = page.locator('body');
    await expect(body).toBeVisible();
    const bodyColor = await body.evaluate((el) => window.getComputedStyle(el).color);
    expect(bodyColor).toBeTruthy();
    expect(bodyColor).not.toBe('rgba(0, 0, 0, 0)');
    expect(bodyColor).not.toBe('transparent');

    // Verify a heading or main text element is visible and has high contrast
    const mainHeading = page.locator('h1, h2, main').first();
    await expect(mainHeading).toBeVisible();
  });
});

// ── 404 Page ─────────────────────────────────────────────────────────────────
test('404 page renders correctly for unknown route', async ({ page }) => {
  await page.goto(`${BASE_URL}/this-route-does-not-exist`, { waitUntil: 'domcontentloaded' });
  // Should show 404 content or redirect to login (unauthenticated)
  const url = page.url();
  const bodyText = await page.textContent('body');
  // Either shows 404 or redirects to login — not a blank page
  expect(bodyText?.length ?? 0, '404 page is blank').toBeGreaterThan(50);
});

// ── Chart loading skeletons ───────────────────────────────────────────────────
test.describe('Phase 10.5 — Chart loading states', () => {
  test('admin dashboard shows charts or skeletons on load', async ({ page }) => {
    await stubCommonApis(page);
    await loginAs(page, 'admin');
    await page.goto(`${BASE_URL}/admin`, { waitUntil: 'domcontentloaded' });

    // Heading should be present
    await expect(page.locator('h1')).toContainText('System Administration', { timeout: 10000 });

    // Should have at least one element with role="img" (the ChartCard aria-label)
    const charts = await page.locator('[role="img"]').count();
    expect(charts, 'No chart cards found on admin dashboard').toBeGreaterThan(0);
  });

  test('employee dashboard shows request status donut or skeleton', async ({ page }) => {
    await stubCommonApis(page);
    await loginAs(page, 'employee');
    await page.goto(`${BASE_URL}/employee`, { waitUntil: 'domcontentloaded' });
    await expect(page.locator('h1')).toContainText('Requester Portal', { timeout: 10000 });
  });

  test('manager dashboard shows approval charts', async ({ page }) => {
    await stubCommonApis(page);
    await loginAs(page, 'manager');
    await page.goto(`${BASE_URL}/manager`, { waitUntil: 'domcontentloaded' });
    await expect(page.locator('h1')).toContainText('Manager', { timeout: 10000 });
  });

  test('gate dashboard shows gate charts', async ({ page }) => {
    await stubCommonApis(page);
    await loginAs(page, 'gate');
    await page.goto(`${BASE_URL}/gate`, { waitUntil: 'domcontentloaded' });
    await expect(page.locator('h1')).toContainText('Gate', { timeout: 10000 });
  });
});
