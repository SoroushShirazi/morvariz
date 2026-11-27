import { defineConfig, devices } from '@playwright/test';

// Backend + frontend are started explicitly (see docs/operations/local-setup.md) so a failing
// server is never masked as a passing test:
//   API: ConnectionStrings__Default=<TestDB> dotnet run --project src/DentalLab.Api --urls http://127.0.0.1:5199
//   WEB: npx vite --port 5173 --strictPort --host 127.0.0.1   (from frontend/)
// Batch73: both endpoints are env-overridable (E2E_WEB_URL / E2E_API_URL) so the
// exact current worktree can be tested on foreign-conflict-free ports; defaults
// preserve the canonical 5173/5199 behavior.
//
// FAIL CLOSED: globalSetup runs scripts/e2e-db-guard.mjs before any project.
// It requires E2E_DB_NAME (matching ^DentalLabOs_Test_E2E(_|$), case-insensitive)
// AND proves the API is actually connected to that database; otherwise the whole
// run aborts with the expected variable/convention in the message. There is no
// fallback to :5199/DentalLabOs_Dev. See frontend/e2e/helpers.ts for the exact
// setup + run commands.
const WEB_URL = process.env.E2E_WEB_URL ?? 'http://127.0.0.1:5173';
export default defineConfig({
  testDir: './e2e',
  globalSetup: './scripts/e2e-db-guard.mjs',
  fullyParallel: false,
  workers: 1,
  timeout: 60_000,
  expect: { timeout: 15_000 },
  use: {
    baseURL: WEB_URL,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    // System Chrome via channel: the Playwright CDN is unreachable from this environment,
    // so the bundled headless-shell binary cannot be downloaded (recorded blocker).
    { name: 'mobile-390', use: { ...devices['Pixel 7'], channel: 'chrome' } },
    {
      name: 'desktop-1280',
      use: { viewport: { width: 1280, height: 800 }, channel: 'chrome' },
    },
  ],
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'playwright-report' }]],
});
