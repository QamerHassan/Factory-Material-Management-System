import { test, expect } from '@playwright/test';

/**
 * E2E – Login page tests
 * Tests: login form validation, bad credentials error, role-redirect, demo fill.
 *
 * Strategy for redirect tests:
 * - We stub /v1/auth/login and /v1/auth/me so the auth chain works without a real backend.
 * - We also stub /v1/auth/refresh (used by the 401 interceptor) to avoid it hitting real localhost.
 * - All other API calls get an empty-success fallback.
 */

const ROLES = [
  { username: 'Admin',    password: '5121472',      role: 'ADMIN',        expectPath: '/admin' },
  { username: 'employee', password: 'Employee123!', role: 'EMPLOYEE',     expectPath: '/employee' },
  { username: 'checker',  password: 'Checker123!',  role: 'CHECKER',      expectPath: '/checker' },
  { username: 'manager',  password: 'Manager123!',  role: 'MANAGER',      expectPath: '/manager' },
  { username: 'gate',     password: 'Gate123!',     role: 'GATE_OPERATOR', expectPath: '/gate' },
];

function makeUser(r: (typeof ROLES)[0]) {
  return {
    id: '1', username: r.username,
    email: `${r.username}@factory.internal`,
    fullName: r.username,
    role: r.role, roles: [r.role],
    isActive: true, permissions: [],
  };
}

async function stubFullAuthChain(page: import('@playwright/test').Page, r: (typeof ROLES)[0]) {
  const user = makeUser(r);

  // 1. Fallback for non-auth API calls (must not intercept auth endpoints)
  await page.route('**/api/v1/**', (route) => {
    if (route.request().url().includes('/auth/')) {
      return route.fallback();
    }
    return route.fulfill({
      status: 200, contentType: 'application/json',
      body: JSON.stringify({ success: true, data: { items: [], totalCount: 0, data: [] } }),
    });
  });

  // 2. Login POST → success
  await page.route('**/v1/auth/login', (route) =>
    route.fulfill({
      status: 200, contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: { accessToken: 'mock-token', refreshToken: 'mock-refresh', user },
      }),
    })
  );

  // 3. /me → success with correct user (called by AuthProvider on mount)
  await page.route('**/v1/auth/me', (route) =>
    route.fulfill({
      status: 200, contentType: 'application/json',
      body: JSON.stringify({ success: true, data: user }),
    })
  );

  // 4. Refresh endpoint → success (prevents the 401-interceptor redirect loop)
  await page.route('**/v1/auth/refresh', (route) =>
    route.fulfill({
      status: 200, contentType: 'application/json',
      body: JSON.stringify({
        success: true,
        data: { accessToken: 'mock-token', refreshToken: 'mock-refresh', user },
      }),
    })
  );
}

/** Minimal stubs for tests that stay on /login (no redirect needed). */
async function stubLoginPageOnly(page: import('@playwright/test').Page) {
  // /me returns 200 with null data → isAuthenticated stays false, no redirect
  await page.route('**/v1/auth/me', (route) =>
    route.fulfill({
      status: 200, contentType: 'application/json',
      body: JSON.stringify({ success: false, data: null }),
    })
  );
  await page.route('**/v1/auth/refresh', (route) =>
    route.fulfill({
      status: 401, contentType: 'application/json',
      body: JSON.stringify({ success: false, message: 'No refresh token' }),
    })
  );
}

// ─── Tests ────────────────────────────────────────────────────────────────────

test.describe('Login page', () => {
  test('renders login form with all elements', async ({ page }) => {
    await stubLoginPageOnly(page);
    await page.goto('/login');
    await expect(page.locator('h1')).toContainText('Factory');
    await expect(page.locator('#login-username')).toBeVisible();
    await expect(page.locator('#login-password')).toBeVisible();
    await expect(page.locator('#login-submit-btn')).toBeVisible();
  });

  test('shows error on empty submission (bypasses HTML5 required)', async ({ page }) => {
    await stubLoginPageOnly(page);
    await page.goto('/login');

    // Remove HTML5 required attrs so our JS guard fires (not browser native validation)
    await page.evaluate(() => {
      document.querySelectorAll('input[required]').forEach((el) => el.removeAttribute('required'));
    });

    await page.locator('#login-submit-btn').click();
    await expect(page.locator('text=Please enter both username and password')).toBeVisible({ timeout: 5000 });
  });

  test('shows error on wrong credentials', async ({ page }) => {
    await page.route('**/v1/auth/login', (route) =>
      route.fulfill({
        status: 401, contentType: 'application/json',
        body: JSON.stringify({ success: false, message: 'Invalid credentials.' }),
      })
    );
    await stubLoginPageOnly(page);
    await page.goto('/login');
    await page.fill('#login-username', 'wronguser');
    await page.fill('#login-password', 'wrongpass');
    await page.locator('#login-submit-btn').click();
    await expect(page.locator('text=Invalid credentials')).toBeVisible({ timeout: 5000 });
  });

  for (const roleData of ROLES) {
    test(`login as ${roleData.role} → redirects to ${roleData.expectPath}`, async ({ page }) => {
      await stubFullAuthChain(page, roleData);
      await page.goto('/login');

      await page.fill('#login-username', roleData.username);
      await page.fill('#login-password', roleData.password);
      await page.locator('#login-submit-btn').click();

      // Wait for URL to leave /login (allow generous time for React state + router.push)
      await expect(page).toHaveURL(new RegExp(roleData.expectPath), { timeout: 12000 });
    });
  }

  test('demo quick-fill buttons populate credentials', async ({ page }) => {
    await stubLoginPageOnly(page);
    await page.goto('/login');
    await page.locator('button', { hasText: 'Employee' }).first().click();
    await expect(page.locator('#login-username')).toHaveValue('employee');
    await expect(page.locator('#login-password')).toHaveValue('Employee123!');
  });
});
