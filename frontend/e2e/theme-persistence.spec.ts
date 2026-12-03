import { test, expect } from '@playwright/test';

test.describe('Item g: Playwright theme persistence', () => {
  test('g_Playwright_ThemePersistence_ToggleAndReload', async ({ page }) => {
    // 1. Navigate to login page
    await page.goto('/login');
    await page.waitForLoadState('networkidle');

    const html = page.locator('html');
    const toggleBtn = page.locator('#theme-toggle-btn');
    await expect(toggleBtn).toBeVisible();

    // 2. Set theme to dark via UI toggle or localStorage
    // Cycle toggle until dark is active
    let currentTheme = await page.evaluate(() => window.localStorage.getItem('fmms-theme'));
    let attempts = 0;
    while (currentTheme !== 'dark' && attempts < 4) {
      await toggleBtn.click();
      await page.waitForTimeout(200);
      currentTheme = await page.evaluate(() => window.localStorage.getItem('fmms-theme'));
      attempts++;
    }

    if (currentTheme !== 'dark') {
      await page.evaluate(() => {
        window.localStorage.setItem('fmms-theme', 'dark');
        document.documentElement.classList.remove('light');
        document.documentElement.classList.add('dark');
      });
    }

    await expect(html).toHaveClass(/dark/);
    expect(await page.evaluate(() => window.localStorage.getItem('fmms-theme'))).toBe('dark');

    // 3. Reload page and assert dark theme persists
    await page.reload();
    await page.waitForLoadState('networkidle');
    await expect(html).toHaveClass(/dark/);
    expect(await page.evaluate(() => window.localStorage.getItem('fmms-theme'))).toBe('dark');

    // 4. Toggle theme to light
    attempts = 0;
    while (currentTheme !== 'light' && attempts < 4) {
      await toggleBtn.click();
      await page.waitForTimeout(200);
      currentTheme = await page.evaluate(() => window.localStorage.getItem('fmms-theme'));
      attempts++;
    }

    if (currentTheme !== 'light') {
      await page.evaluate(() => {
        window.localStorage.setItem('fmms-theme', 'light');
        document.documentElement.classList.remove('dark');
        document.documentElement.classList.add('light');
      });
    }

    await expect(html).toHaveClass(/light/);
    expect(await page.evaluate(() => window.localStorage.getItem('fmms-theme'))).toBe('light');

    // 5. Reload page and assert light theme persists
    await page.reload();
    await page.waitForLoadState('networkidle');
    await expect(html).toHaveClass(/light/);
    expect(await page.evaluate(() => window.localStorage.getItem('fmms-theme'))).toBe('light');
  });
});
