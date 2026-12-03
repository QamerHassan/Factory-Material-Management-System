import { test, expect } from '@playwright/test';
import * as fs from 'fs';
import * as path from 'path';

const TEST_BACKEND_PORT = process.env.TEST_BACKEND_PORT || '5100';
const API_BASE = `http://localhost:${TEST_BACKEND_PORT}/api/v1`;

async function loginApi(username: string, password: string): Promise<{ token: string; user: unknown }> {
  const res = await fetch(`${API_BASE}/auth/login`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ usernameOrEmail: username, password }),
  });
  if (!res.ok) {
    throw new Error(`Login failed for ${username}: ${res.statusText}`);
  }
  const json = await res.json();
  return { token: json.data.accessToken, user: json.data.user };
}

test.describe('Phase C1: Recipe Scaling and Shortage Warning in Light and Dark Themes', () => {
  let adminToken: string;
  let adminUser: unknown;

  test.beforeAll(async () => {
    const auth = await loginApi('Admin', '5121472');
    adminToken = auth.token;
    adminUser = auth.user;
  });

  test('Recipe screen displays scaling calculator, computes shortage, and renders in both light and dark themes', async ({
    page,
  }) => {
    const screenshotDir = path.resolve(process.cwd(), 'test-results', 'screenshots');
    if (!fs.existsSync(screenshotDir)) {
      fs.mkdirSync(screenshotDir, { recursive: true });
    }

    page.on('console', (msg) => console.log('BROWSER LOG:', msg.text()));
    page.on('response', async (res) => {
      if (!res.ok() && res.url().includes('/api/')) {
        console.log(`HTTP ERROR ${res.status()} ${res.url()}:`, await res.text().catch(() => ''));
      }
    });

    // 1. Inject Admin authentication and start in Light Theme
    await page.addInitScript(
      (data: { token: string; user: any }) => {
        window.localStorage.setItem('accessToken', data.token);
        window.localStorage.setItem('user', JSON.stringify(data.user));
        window.localStorage.setItem('fmms-theme', 'light');
      },
      { token: adminToken, user: adminUser }
    );

    // 2. Navigate to Recipes list
    await page.goto('/admin/recipes');
    await page.waitForLoadState('networkidle');

    const html = page.locator('html');
    await expect(html).toHaveClass(/light/);

    // Verify recipes page title and recipe cards
    await expect(page.locator('text=Bill of Materials & Recipes')).toBeVisible();

    // Look for Chocolate Cake recipe card
    const scaleLink = page.locator('div:has-text("Chocolate Cake 500g") a:has-text("Scale & Shortages")').first();
    await expect(scaleLink).toBeVisible({ timeout: 10000 });

    // 3. Navigate to details/scaling screen using the recipe link href
    const href = await scaleLink.getAttribute('href');
    expect(href).toBeTruthy();
    await page.goto(href!);
    await page.waitForLoadState('networkidle');

    // Verify detail screen loaded
    await expect(page.locator('text=Batch Scaling & Stock Shortage Check')).toBeVisible();
    await expect(page.locator('text=Standard Batch Size')).toBeVisible();

    // Verify Shortage Warning banner is displayed for initial batch
    const shortageBanner = page.locator('text=Shortage Warning: Insufficient Available Inventory');
    await expect(shortageBanner).toBeVisible({ timeout: 10000 });

    // Verify ingredient line shortage badge appears ("Short by")
    const shortageBadge = page.locator('text=Short by').first();
    await expect(shortageBadge).toBeVisible();

    // Verify Planned Output input exists
    const plannedInput = page.locator('input[type="number"]').first();
    await expect(plannedInput).toBeVisible();

    // Verify quick multiplier buttons exist and test clicking 2x
    const mult2x = page.locator('button:has-text("2x")');
    await expect(mult2x).toBeVisible();
    await mult2x.click();
    await page.waitForTimeout(400);

    // Verify multiplier updated scale factor text
    await expect(page.locator('text=Scale Factor: 2.00x')).toBeVisible();

    // 5. Capture Light Theme Screenshot
    const lightScreenshot = path.join(screenshotDir, 'recipe-scaling-shortage-light.png');
    await page.screenshot({ path: lightScreenshot, fullPage: true });
    expect(fs.existsSync(lightScreenshot)).toBeTruthy();

    // 6. Switch to Dark Theme
    await page.evaluate(() => {
      window.localStorage.setItem('fmms-theme', 'dark');
      document.documentElement.classList.remove('light');
      document.documentElement.classList.add('dark');
    });

    await expect(html).toHaveClass(/dark/);

    // Verify scaling calculator and shortage warning remain visible in dark theme
    await expect(page.locator('text=Batch Scaling & Stock Shortage Check')).toBeVisible();
    await expect(shortageBanner).toBeVisible();
    await expect(shortageBadge).toBeVisible();

    // 7. Capture Dark Theme Screenshot
    const darkScreenshot = path.join(screenshotDir, 'recipe-scaling-shortage-dark.png');
    await page.screenshot({ path: darkScreenshot, fullPage: true });
    expect(fs.existsSync(darkScreenshot)).toBeTruthy();
  });
});
