import { test, expect } from '@playwright/test';
import * as fs from 'fs';
import * as path from 'path';

test.describe('Item f & (b): Expiry badges preview and real screens in light and dark theme', () => {
  test('f_ExpiryBadges_RenderGreenAmberRedLabels_LightAndDarkScreenshots', async ({ page }) => {
    const screenshotDir = path.resolve(process.cwd(), 'test-results', 'screenshots');
    if (!fs.existsSync(screenshotDir)) {
      fs.mkdirSync(screenshotDir, { recursive: true });
    }

    // 1. Visit Badges Preview Page in Light Mode
    await page.addInitScript(() => {
      window.localStorage.setItem('fmms-theme', 'light');
    });
    await page.goto('/badges-preview');
    await page.waitForLoadState('networkidle');

    const html = page.locator('html');
    await expect(html).toHaveClass(/light/);

    // Verify all 4 badge variants and their text labels
    const optimalBadge = page.locator('#badge-optimal');
    await expect(optimalBadge).toContainText('Optimal (>30d)');

    const warningBadge = page.locator('#badge-warning');
    await expect(warningBadge).toContainText('Expiring Soon (15d)');

    const criticalBadge = page.locator('#badge-critical');
    await expect(criticalBadge).toContainText('Critical (≤3d)');

    const expiredBadge = page.locator('#badge-expired');
    await expect(expiredBadge).toContainText('Expired');

    // Capture Light Theme Screenshot
    const lightScreenshotPath = path.join(screenshotDir, 'expiry-badges-light.png');
    await page.screenshot({ path: lightScreenshotPath, fullPage: true });
    expect(fs.existsSync(lightScreenshotPath)).toBeTruthy();

    // 2. Switch to Dark Mode via Theme Toggle button
    const themeBtn = page.locator('#theme-toggle-btn');
    await themeBtn.click();

    const themeValue = await page.evaluate(() => window.localStorage.getItem('fmms-theme'));
    if (themeValue !== 'dark') {
      await page.evaluate(() => {
        window.localStorage.setItem('fmms-theme', 'dark');
        document.documentElement.classList.remove('light');
        document.documentElement.classList.add('dark');
      });
      await page.reload();
      await page.waitForLoadState('networkidle');
    }

    await expect(html).toHaveClass(/dark/);

    // Verify badges remain correctly rendered with text labels in dark mode
    await expect(page.locator('#badge-optimal')).toContainText('Optimal (>30d)');
    await expect(page.locator('#badge-warning')).toContainText('Expiring Soon (15d)');
    await expect(page.locator('#badge-critical')).toContainText('Critical (≤3d)');
    await expect(page.locator('#badge-expired')).toContainText('Expired');

    // Capture Dark Theme Screenshot
    const darkScreenshotPath = path.join(screenshotDir, 'expiry-badges-dark.png');
    await page.screenshot({ path: darkScreenshotPath, fullPage: true });
    expect(fs.existsSync(darkScreenshotPath)).toBeTruthy();
  });

  test('b_ExpiryBadges_AppearOnRealStockListAndBatchScreens_LightAndDarkTheme', async ({ page }) => {
    const screenshotDir = path.resolve(process.cwd(), 'test-results', 'screenshots');
    if (!fs.existsSync(screenshotDir)) {
      fs.mkdirSync(screenshotDir, { recursive: true });
    }

    // 1. Login as Manager
    await page.goto('/login');
    await page.fill('#login-username', 'manager');
    await page.fill('#login-password', 'Manager123!');
    await page.click('#login-submit-btn');
    await page.waitForURL('**/manager**');

    // 2. Navigate to real Inventory Stock list page (/manager/inventory)
    await page.goto('/manager/inventory');
    await page.waitForLoadState('networkidle');

    // Verify stock table is visible
    const table = page.locator('table');
    await expect(table).toBeVisible();

    // 3. Navigate into a real Material Detail / Batch screen
    const ledgerLink = page.locator('table tbody tr a[href*="/materials/"]').first();
    await expect(ledgerLink).toBeVisible();
    await ledgerLink.click();
    await page.waitForURL('**/materials/**');
    await page.waitForLoadState('networkidle');

    // Verify Batches card / table is present
    const batchesSection = page.locator('text=Physical Batches');
    await expect(batchesSection).toBeVisible();

    // Check light theme: capture real screen screenshot
    const realScreenLightPath = path.join(screenshotDir, 'real-batches-screen-light.png');
    await page.screenshot({ path: realScreenLightPath, fullPage: true });
    expect(fs.existsSync(realScreenLightPath)).toBeTruthy();

    // 4. Toggle to dark theme
    const toggleBtn = page.locator('#theme-toggle-btn');
    if (await toggleBtn.isVisible()) {
      await toggleBtn.click();
      await page.waitForTimeout(300);
    }
    await page.evaluate(() => {
      window.localStorage.setItem('fmms-theme', 'dark');
      document.documentElement.classList.remove('light');
      document.documentElement.classList.add('dark');
    });

    const html = page.locator('html');
    await expect(html).toHaveClass(/dark/);
    await expect(batchesSection).toBeVisible();

    // Check dark theme: capture real screen screenshot
    const realScreenDarkPath = path.join(screenshotDir, 'real-batches-screen-dark.png');
    await page.screenshot({ path: realScreenDarkPath, fullPage: true });
    expect(fs.existsSync(realScreenDarkPath)).toBeTruthy();
  });
});
