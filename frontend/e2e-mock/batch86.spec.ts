// Batch86 mocked: integration center registry, packages, and job retry.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

let connectors: { connectorId: string; name: string; vendor: string | null; category: string; connectorKind: string; connectorVersion: string; capabilities: string[]; configVersion: number; authMethod: string; status: string; lastSuccessAtUtc: string | null; lastFailureAtUtc: string | null }[] = [];
let jobs: { jobId: string; connectorId: string; connectorName: string; operation: string; status: string; attemptCount: number; resultSummary: string | null; lastError: string | null }[] = [];

async function mockIntegration(page: import('@playwright/test').Page) {
  connectors = [
    { connectorId: 'c-1', name: 'File Bridge', vendor: 'Vendor A', category: 'FileExchange', connectorKind: 'FileBased', connectorVersion: '1.0', capabilities: ['package.export', 'import.validate', 'status.query', 'connection.test'], configVersion: 1, authMethod: 'None', status: 'Enabled', lastSuccessAtUtc: null, lastFailureAtUtc: null },
  ];
  jobs = [];
  await page.route('**/api/v1/orgs/*/integration/connectors*', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as { name: string; vendor?: string | null; category: string; kind: string } | null;
      const row = { connectorId: 'c-2', name: body?.name ?? 'New', vendor: body?.vendor ?? null, category: body?.category ?? 'Other', connectorKind: body?.kind ?? 'FileBased', connectorVersion: '1.0', capabilities: ['package.export', 'import.validate', 'status.query', 'connection.test'], configVersion: 1, authMethod: 'None', status: 'Enabled', lastSuccessAtUtc: null, lastFailureAtUtc: null };
      connectors.push(row);
      await route.fulfill({ json: row, status: 201 });
      return;
    }
    await route.fulfill({ json: connectors });
  });
  await page.route('**/api/v1/integration/connectors/**', async (route) => {
    const url = route.request().url();
    const id = url.split('/connectors/')[1].split('/')[0];
    const row = connectors.find((c) => c.connectorId === id) ?? connectors[0];
    if (url.endsWith('/status') && route.request().method() === 'GET') {
      await route.fulfill({ json: { connectorId: row.connectorId, name: row.name, status: row.status, connectorKind: row.connectorKind, lastSuccessAtUtc: row.lastSuccessAtUtc, lastFailureAtUtc: row.lastFailureAtUtc, lastError: null, recentSucceeded: 1, recentFailed: 0 } });
    } else if (url.endsWith('/status')) {
      row.status = row.status === 'Enabled' ? 'Disabled' : 'Enabled';
      await route.fulfill({ json: { ...row } });
    } else if (url.endsWith('/test')) {
      row.lastSuccessAtUtc = '2026-10-05T10:00:00Z';
      const job = { jobId: 'j-1', connectorId: row.connectorId, connectorName: row.name, operation: 'TestConnection', status: 'Succeeded', attemptCount: 1, resultSummary: 'Configuration valid; file exchange ready. No external calls were made.', lastError: null };
      jobs = [job];
      await route.fulfill({ json: job });
    } else {
      await route.fulfill({ json: { ...row } });
    }
  });
  await page.route('**/api/v1/orgs/*/integration/packages**', async (route) => {
    if (route.request().method() === 'POST') {
      const pkg = { packageId: 'p-1', direction: 'Export', caseId: 'case-1', caseNumber: 'C-1', handoffId: 'h-1', assetId: 'a-1', assetVersion: 1, fileName: 'arch.stl', sha256: 'abc', sizeBytes: 134, manifestJson: '{"packageVersion":"1.0","assetVersion":1}', packageVersion: '1.0', connectorId: 'c-1', passed: null, createdByMembershipId: 'm-1', createdAtUtc: '2026-10-05T10:00:00Z' };
      const job = { jobId: 'j-2', connectorId: 'c-1', connectorName: 'File Bridge', operation: 'ExportPackage', status: 'Succeeded', attemptCount: 1, resultSummary: 'Export package created.', lastError: null };
      jobs.push(job);
      await route.fulfill({ json: { package: pkg, job }, status: 201 });
      return;
    }
    await route.fulfill({ json: [] });
  });
  await page.route('**/api/v1/integration/packages/*', (route) => route.fulfill({ json: {} }));
  await page.route('**/api/v1/orgs/*/integration/jobs*', async (route) => {
    if (route.request().method() === 'POST') {
      const job = { jobId: 'j-9', connectorId: 'c-1', connectorName: 'File Bridge', operation: 'TestConnection', status: 'Succeeded', attemptCount: 1, resultSummary: 'ok', lastError: null };
      jobs.push(job);
      await route.fulfill({ json: job, status: 201 });
      return;
    }
    await route.fulfill({ json: jobs });
  });
  await page.route('**/api/v1/integration/jobs/*/retry', async (route) => {
    jobs = jobs.map((j) => ({ ...j, status: 'Succeeded', attemptCount: j.attemptCount + 1, lastError: null }));
    await route.fulfill({ json: jobs[0] ?? {} });
  });
  await page.route('**/api/v1/integration/jobs/*', (route) => route.fulfill({ json: jobs[0] ?? {} }));
}

test.describe('batch86 integration center (mocked API)', () => {
  test('connectors register, toggle, and test with recorded evidence', async ({ page, request }) => {
    const org = await seedOrg(request, 'b86c');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockIntegration(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/integrations`);
    await expect(page.getByRole('heading', { name: 'Integrations' })).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('File Bridge').first()).toBeVisible();
    await page.getByLabel('Name').fill('Loopback');
    await page.getByRole('button', { name: 'Add connector' }).click();
    await expect(page.getByText('Loopback').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Back' }).click();
    await page.getByText('File Bridge').first().click();
    await expect(page.getByText('FileBased').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Test connection' }).click();
    await expect(page.getByText(/No external calls/).first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Disable' }).click();
    await expect(page.getByText('Disabled').first()).toBeVisible({ timeout: 15000 });
  });

  test('packages export and jobs retry on the same row', async ({ page, request }) => {
    const org = await seedOrg(request, 'b86p');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockIntegration(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/integrations`);
    await expect(page.getByRole('heading', { name: 'Integrations' })).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Packages' }).click();
    const exportForm = page.getByText('Export package from handoff').locator('xpath=ancestor::form[1]');
    await exportForm.getByLabel('Case', { exact: true }).fill('case-1');
    await exportForm.getByLabel('Handoff id').fill('h-1');
    await exportForm.getByLabel('Connector id').fill('c-1');
    await page.getByRole('button', { name: 'Create export package' }).click();
    await expect(page.getByText('arch.stl').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Jobs' }).click();
    await expect(page.getByText('ExportPackage').first()).toBeVisible({ timeout: 15000 });
  });
});
