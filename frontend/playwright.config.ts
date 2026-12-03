import { defineConfig, devices } from '@playwright/test';
import fs from 'fs';
import path from 'path';

function resolveDbPassword(): string {
  if (process.env.DB_PASSWORD) {
    return process.env.DB_PASSWORD;
  }
  const candidateFiles = [
    path.resolve(__dirname, '.env.test'),
    path.resolve(__dirname, '../.env.test'),
    path.resolve(__dirname, '.env'),
    path.resolve(__dirname, '../.env'),
  ];
  for (const envPath of candidateFiles) {
    if (fs.existsSync(envPath)) {
      const content = fs.readFileSync(envPath, 'utf8');
      for (const line of content.split('\n')) {
        const trimmed = line.trim();
        if (trimmed.startsWith('#') || !trimmed) continue;
        if (trimmed.startsWith('DB_PASSWORD=')) {
          const val = trimmed.slice('DB_PASSWORD='.length).trim().replace(/^["']|["']$/g, '');
          if (val) return val;
        }
      }
    }
  }
  throw new Error(
    "FATAL: Database password is not configured! Please set the 'DB_PASSWORD' environment variable " +
    "or provide it in a gitignored '.env.test' file before running Playwright tests."
  );
}

const dbPassword = resolveDbPassword();
const TEST_BACKEND_PORT = process.env.TEST_BACKEND_PORT || '5100';
const TEST_FRONTEND_PORT = process.env.TEST_FRONTEND_PORT || '3001';

export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  forbidOnly: !!process.env.CI,
  retries: 0,
  workers: 1,
  reporter: 'list',
  use: {
    baseURL: process.env.PLAYWRIGHT_BASE_URL || `http://localhost:${TEST_FRONTEND_PORT}`,
    trace: 'on-first-retry',
    headless: true,
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] },
    },
  ],
  webServer: [
    {
      command: `dotnet ../backend/.artifacts-test/bin/FactoryMms.Api/debug/FactoryMms.Api.dll --urls http://localhost:${TEST_BACKEND_PORT}`,
      url: `http://localhost:${TEST_BACKEND_PORT}/api/v1/health`,
      reuseExistingServer: false,
      env: {
        // Playwright always runs the test API against the TEST database on port 5100.
        // It never reuses or interferes with a dev backend on port 5000.
        DB_NAME: 'FactoryManagementSystem_Test',
        ConnectionStrings__DefaultConnection: `Host=localhost;Port=5432;Database=FactoryManagementSystem_Test;Username=postgres;Password=${dbPassword}`,
        DB_PASSWORD: dbPassword,
        JWT_SECRET: 'super_secret_jwt_key_factory_material_tracking_system_2026_secure!',
        ASPNETCORE_ENVIRONMENT: 'Development',
        ASPNETCORE_URLS: `http://localhost:${TEST_BACKEND_PORT}`,
      },
      timeout: 120000,
    },
    {
      command: `cmd /c npx next dev -p ${TEST_FRONTEND_PORT}`,
      url: `http://localhost:${TEST_FRONTEND_PORT}`,
      reuseExistingServer: false,
      env: {
        PORT: TEST_FRONTEND_PORT,
        TEST_FRONTEND: 'true',
        NEXT_PUBLIC_API_URL: `http://localhost:${TEST_BACKEND_PORT}/api`,
      },
      timeout: 120000,
    },
  ],
});
