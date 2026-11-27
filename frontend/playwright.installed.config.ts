import { defineConfig, devices } from '@playwright/test';

// Installed-app UI probe: points at a real running installation (default 5199)
// with real credentials. No dev-inbox seeding and no E2E database guard, because
// this target is the Production profile the installer creates.
const WEB_URL = process.env.INSTALLED_WEB_URL ?? 'http://127.0.0.1:5199';

export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  workers: 1,
  timeout: 120_000,
  expect: { timeout: 20_000 },
  use: {
    baseURL: WEB_URL,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'installed-desktop', use: { viewport: { width: 1280, height: 800 }, channel: 'chrome' } },
    { name: 'installed-mobile', use: { ...devices['Pixel 7'], channel: 'chrome' } },
  ],
  reporter: [['line']],
});
