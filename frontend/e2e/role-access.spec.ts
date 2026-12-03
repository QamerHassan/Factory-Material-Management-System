import { test, expect } from '@playwright/test';
import { MOCK_USERS } from './helpers/auth';

/**
 * E2E – Role-restricted page access tests
 *
 * Key insight: the axios 401-interceptor in api.ts calls /v1/auth/refresh on 401.
 * If /refresh is not stubbed it hits the real server (offline) → clears localStorage
 * → window.location.href = '/login'. Every test MUST stub /refresh.
 *
 * Pattern for "unauthenticated" tests:
 *   - /me returns { success: false } (200, no data) so AuthProvider sets isLoading=false, user=null
 *   - /refresh returns 401 to break the refresh loop cleanly
 *
 * Pattern for "authenticated" tests:
 *   - Use injectAuth helper (sets localStorage)
 *   - /me returns correct user object (200)
 *   - /refresh returns 200 (won't be needed but avoids network errors)
 *   - All other API calls return empty success
 */

/** Stubs that simulate an unauthenticated browser (no token, no user). */
async function stubUnauthenticated(page: import('@playwright/test').Page) {
  await page.route('**/v1/auth/me', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: false, data: null }),
    })
  );
  await page.route('**/v1/auth/refresh', (route) =>
    route.fulfill({
      status: 401,
      contentType: 'application/json',
      body: JSON.stringify({ success: false }),
    })
  );
}

/** Stubs that simulate a fully authenticated session for a given role key. */
async function stubAuthenticated(
  page: import('@playwright/test').Page,
  role: keyof typeof MOCK_USERS
) {
  const user = MOCK_USERS[role];

  // Inject localStorage token before any navigation
  await page.addInitScript(([u]) => {
    localStorage.setItem('accessToken', 'mock-jwt-token');
    localStorage.setItem('refreshToken', 'mock-refresh-token');
    localStorage.setItem('user', JSON.stringify(u));
  }, [user]);

  // Stub /me to return the user so AuthProvider re-validates successfully
  await page.route('**/v1/auth/me', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: user }),
    })
  );

  // Stub /refresh (won't fire normally, but prevents real-network errors)
  await page.route('**/v1/auth/refresh', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: { accessToken: 'mock-jwt-token', refreshToken: 'mock-refresh-token', user } }),
    })
  );

  // Stub all other API calls with empty success
  await page.route('**/api/v1/**', (route) => {
    if (route.request().url().includes('/auth/')) {
      return route.fallback();
    }
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ success: true, data: { items: [], totalCount: 0, data: [] } }),
    });
  });
}

// ─── Unauthenticated redirect tests ──────────────────────────────────────────

test.describe('Role-restricted access', () => {
  test('unauthenticated user visiting /admin → redirected to /login', async ({ page }) => {
    await stubUnauthenticated(page);
    await page.goto('/admin');
    await expect(page).toHaveURL(/\/login/, { timeout: 8000 });
  });

  test('unauthenticated user visiting /gate → redirected to /login', async ({ page }) => {
    await stubUnauthenticated(page);
    await page.goto('/gate');
    await expect(page).toHaveURL(/\/login/, { timeout: 8000 });
  });

  test('unauthenticated user visiting /manager → redirected to /login', async ({ page }) => {
    await stubUnauthenticated(page);
    await page.goto('/manager');
    await expect(page).toHaveURL(/\/login/, { timeout: 8000 });
  });

  // ─── Wrong-role access ──────────────────────────────────────────────────────

  test('employee cannot access /admin page — AppShell shows "Access Restricted"', async ({ page }) => {
    await stubAuthenticated(page, 'employee');

    await page.goto('/admin');
    await page.waitForTimeout(3000);

    const url = page.url();
    const isRedirected = !url.includes('/admin');
    // AppShell (lines 102–123) renders an 'Access Restricted' panel for wrong roles
    const hasRestrictedMsg = await page
      .locator('text=Access Restricted')
      .isVisible()
      .catch(() => false);

    expect(isRedirected || hasRestrictedMsg).toBeTruthy();
  });

  // ─── Correct-role access ────────────────────────────────────────────────────

  test('employee dashboard loads on /employee', async ({ page }) => {
    await stubAuthenticated(page, 'employee');
    await page.goto('/employee');
    await page.waitForTimeout(2000);
    await expect(page).toHaveURL(/\/employee/);
  });

  test('gate operator dashboard loads on /gate', async ({ page }) => {
    await stubAuthenticated(page, 'gate');
    await page.goto('/gate');
    await page.waitForTimeout(2000);
    await expect(page).toHaveURL(/\/gate/);
  });

  test('checker dashboard loads on /checker', async ({ page }) => {
    await stubAuthenticated(page, 'checker');
    await page.goto('/checker');
    await page.waitForTimeout(2000);
    await expect(page).toHaveURL(/\/checker/);
  });

  test('manager dashboard loads on /manager', async ({ page }) => {
    await stubAuthenticated(page, 'manager');
    await page.goto('/manager');
    await page.waitForTimeout(2000);
    await expect(page).toHaveURL(/\/manager/);
  });
});
