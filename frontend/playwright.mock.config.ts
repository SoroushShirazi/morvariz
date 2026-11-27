// Batch67 mocked-interaction config: runs ONLY frontend/e2e-mock/*.spec.ts against
// a same-worktree vite dev server on :5190 with per-test HTTP route mocks.
// It never touches the shared :5199/:5173 servers, never runs fixtures against a
// shared database, and never executes the historical e2e gate (see run-e2e.ps1).
import { defineConfig, devices } from '@playwright/test';

export default defineConfig({
  testDir: './e2e-mock',
  fullyParallel: false,
  workers: 1,
  timeout: 60_000,
  expect: { timeout: 15_000 },
  use: {
    // Batch73: overridable (E2E_MOCK_URL) so the mock layer runs against the
    // exact current worktree on any free port; default preserves :5190.
    baseURL: process.env.E2E_MOCK_URL ?? 'http://127.0.0.1:5190',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    // System Chrome via channel: the Playwright CDN is unreachable from this
    // environment, so the bundled headless-shell binary cannot be downloaded.
    { name: 'desktop-1280', use: { viewport: { width: 1280, height: 800 }, channel: 'chrome' } },
  ],
  reporter: [['list']],
});
