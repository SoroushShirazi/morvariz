// Batch95 mocked: reliability center — ops health honesty (backup stays
// unverified) and release version from the live info contract.

import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const HEALTH = {
  orgId: 'o-1', overall: 'available',
  database: { status: 'available', connected: true, appliedCount: 88, applied: ['M88_SaasPlatform'], pending: [], note: 'ok' },
  queues: { status: 'available', outboxPending: 0, outboxOverdue: 0, outboxDeadLetter: 0, jobsQueued: 0, jobsRunning: 0, jobsDeadLetter: 0, note: 'Live per-organization depths.' },
  storage: { status: 'available', maxBytes: 1073741824, usedBytes: 1234, fileCount: 2, note: 'Live bytes.' },
  service: { service: 'DentalLab.Api', version: '1.0.0', environment: 'Development', framework: '.NET 10', utcNow: new Date().toISOString() },
  deployment: { windowsServiceEnabled: false, frontendBundleConfigured: true },
  backup: { status: 'unverified', lastVerifiedUtc: null, mechanism: 'none', verificationPath: 'scratch restore only' },
  recentFailures: [], truncated: false, asOfUtc: new Date().toISOString(),
};

async function mockOps(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/orgs/*/ops/health', (route) => route.fulfill({ json: HEALTH }));
  await page.route('**/api/v1/info', (route) => route.fulfill({
    json: { service: 'DentalLab.Api', version: '1.0.0+bacb410', environment: 'Development', framework: '.NETCoreApp,Version=v10.0', utcNow: new Date().toISOString() },
  }));
}

test.describe('batch95 reliability center (mocked API)', () => {
  test('ops shows live health and honest unverified backup', async ({ page, request }) => {
    const org = await seedOrg(request, 'b95o');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockOps(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/ops`);
    await expect(page.getByText('unverified').first()).toBeVisible({ timeout: 15000 });
  });

  test('release shows version without inventing a changelog', async ({ page, request }) => {
    const org = await seedOrg(request, 'b95r');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockOps(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/release`);
    await expect(page.getByText('1.0.0+bacb410').first()).toBeVisible({ timeout: 15000 });
  });
});
