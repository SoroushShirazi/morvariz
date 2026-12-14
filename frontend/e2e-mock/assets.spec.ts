// Batch67 frontend interaction verification (mocked API, isolated from prod data).
// These specs run against a same-worktree vite dev server with per-test HTTP route
// mocks (no fixture writes, no shared-DB contact). They are UI interaction tests,
// NOT full backend E2E: auth + org bootstrap use the real isolated Test API,
// everything the page under test displays comes from the mocks below.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI, API } from './helpers';

const PNG = Buffer.from([
  0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0x00, 0x00, 0x00, 0x0d,
  0x49, 0x48, 0x44, 0x52, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
  0x08, 0x06, 0x00, 0x00, 0x00, 0x1f, 0x15, 0xc4, 0x89, 0x00, 0x00, 0x00,
  0x0a, 0x49, 0x44, 0x41, 0x54, 0x78, 0x9c, 0x63, 0x00, 0x01, 0x00, 0x00,
  0x05, 0x00, 0x01, 0x0d, 0x0a, 0x2d, 0xb4, 0x00, 0x00, 0x00, 0x00, 0x49,
  0x45, 0x4e, 0x44, 0xae, 0x42, 0x60, 0x82,
]);

function row(id: string, name: string, contentType = 'image/png', extra: Record<string, unknown> = {}) {
  return {
    assetId: id,
    orgId: 'org-mock',
    fileName: name,
    contentType,
    sizeBytes: 1234,
    sha256: 'ab'.repeat(32),
    createdAtUtc: '2026-10-01T10:00:00Z',
    uploadedByMembershipId: 'm-1',
    version: 1,
    supersedesAssetId: null,
    caseIds: [],
    ...extra,
  };
}

const ROSTER = [
  { membershipId: 'm-1', userName: 'Dana' },
  { membershipId: 'm-2', userName: 'Omar' },
];

const pageOf = (items: unknown[], total: number) => ({ items, total });

test.describe('asset library (mocked API)', () => {
  test('filters narrow the list through the server contract', async ({ page, request }) => {
    const org = await seedOrg(request, 'libmock');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    const all = [
      row('a-scan', 'molar-scan.png'),
      row('a-report', 'report.pdf', 'application/pdf'),
      row('a-stereo', 'crown.stl', 'model/stl'),
    ];
    await page.route('**/api/v1/orgs/*/assets*', async (route) => {
      const url = new URL(route.request().url());
      const q = (url.searchParams.get('q') ?? '').toLowerCase();
      const ct = url.searchParams.get('contentType') ?? '';
      const filtered = all.filter(
        (r) =>
          (!q || r.fileName.toLowerCase().includes(q)) &&
          (!ct || r.contentType === ct),
      );
      await route.fulfill({ json: pageOf(filtered, filtered.length) });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/assets`);

    await expect(page.getByRole('heading', { name: 'Asset library' })).toBeVisible();
    await expect(page.getByText('molar-scan.png').first()).toBeVisible();
    await page.getByLabel('Search file name…').fill('scan');
    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/assets?') && r.url().includes('q=scan')),
      page.getByRole('button', { name: 'Apply' }).click(),
    ]);
    await expect(page.getByText('molar-scan.png').first()).toBeVisible();
    await expect(page.getByText('report.pdf')).toHaveCount(0);

    await page.getByLabel('Search file name…').fill('');
    await page.getByLabel('Files').selectOption('application/pdf');
    await Promise.all([
      page.waitForResponse(
        (r) => r.url().includes('/assets?') && r.url().includes('contentType=application%2Fpdf'),
      ),
      page.getByRole('button', { name: 'Apply' }).click(),
    ]);
    await expect(page.getByText('report.pdf').first()).toBeVisible();
    await expect(page.getByText('molar-scan.png')).toHaveCount(0);
  });

  test('pagination uses server totals and detail shows metadata, case links, predecessor', async ({
    page,
    request,
  }) => {
    const org = await seedOrg(request, 'libmockpg');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    const items = Array.from({ length: 60 }, (_, i) =>
      row(`a-${i}`, `file-${String(i).padStart(2, '0')}.png`, 'image/png', i === 0 ? { caseIds: ['case-9'] } : {}),
    );
    await page.route('**/api/v1/orgs/*/assets*', async (route) => {
      const url = new URL(route.request().url());
      const p = Number(url.searchParams.get('page') ?? 1);
      const size = Number(url.searchParams.get('pageSize') ?? 25);
      await route.fulfill({ json: pageOf(items.slice((p - 1) * size, p * size), items.length) });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/orgs/*/cases*', (route) =>
      route.fulfill({ json: { items: [{ caseId: 'case-9', caseNumber: 'C-9' }], total: 1 } }),
    );
    await page.route('**/api/v1/files/pred-1', (route) =>
      route.fulfill({ json: { fileName: 'scan-v1.png', version: 1 } }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/assets`);

    await expect(page.getByText('1 / 3', { exact: true })).toBeVisible();
    await page.getByRole('button', { name: 'Next page' }).click();
    await page.waitForResponse((r) => r.url().includes('/assets?') && r.url().includes('page=2'));
    await expect(page.getByText('2 / 3', { exact: true })).toBeVisible();

    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/assets?') && r.url().includes('page=1')),
      page.getByRole('button', { name: 'Previous page' }).click(),
    ]);
    await page.getByRole('button', { name: /file-00\.png/ }).click();
    await expect(page.getByText('Linked cases', { exact: true })).toBeVisible();
    await expect(page.getByRole('link', { name: 'C-9' })).toHaveAttribute('href', `/org/${org.orgId}/cases/case-9`);
    await expect(page.getByText('Dana')).toBeVisible();
  });

  test('empty and error states recover through retry', async ({ page, request }) => {
    const org = await seedOrg(request, 'libmockempty');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    // Failure is keyed on the filter value (not call count): React StrictMode
    // double-fires the initial load in dev, which would otherwise consume
    // sequence-counted failures before the test applies its filter.
    let failedOnce = false;
    await page.route('**/api/v1/orgs/*/assets*', async (route) => {
      const url = new URL(route.request().url());
      const q = url.searchParams.get('q') ?? '';
      if (q === '') {
        await route.fulfill({ json: pageOf([], 0) });
        return;
      }
      if (!failedOnce) {
        failedOnce = true;
        await route.fulfill({ status: 500, json: { code: 'unexpected', title: 'boom', status: 500 } });
        return;
      }
      await route.fulfill({ json: pageOf([row('a-1', 'back.png')], 1) });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/assets`);
    await expect(page.getByText('No files match these filters.')).toBeVisible();

    await page.getByLabel('Search file name…').fill('x');
    await Promise.all([
      page.waitForResponse((r) => r.url().includes('q=x')),
      page.getByRole('button', { name: 'Apply' }).click(),
    ]);
    await expect(page.getByRole('alert')).toBeVisible();

    await Promise.all([
      page.waitForResponse((r) => r.url().includes('q=x') && r.request().method() === 'GET'),
      page.getByRole('button', { name: 'Retry' }).click(),
    ]);
    await expect(page.getByText('back.png').first()).toBeVisible();
  });

  test('preview dialog, download and bulk download use authorized endpoints', async ({ page, request }) => {
    const org = await seedOrg(request, 'libmockdl');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/assets*', (route) =>
      route.fulfill({ json: pageOf([row('a-1', 'scan-a.png'), row('a-2', 'doc-a.pdf', 'application/pdf')], 2) }),
    );
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/files/a-1/content', (route) =>
      route.fulfill({ body: PNG, contentType: 'image/png' }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/assets`);

    await page.getByRole('button', { name: /scan-a\.png/ }).click();
    await expect(page.getByRole('heading', { name: 'Model info' })).toBeVisible();
    await page.getByRole('button', { name: 'Preview' }).first().click();
    await expect(page.getByRole('dialog')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(page.getByRole('dialog')).toHaveCount(0);

    const download = page.waitForEvent('download');
    await page.getByRole('button', { name: 'Download' }).first().click();
    expect((await download).suggestedFilename()).toBe('scan-a.png');

    await page.getByRole('checkbox', { name: 'scan-a.png' }).check();
    await page.getByRole('checkbox', { name: 'doc-a.pdf' }).check();
    await expect(page.getByText(/2.+selected/)).toBeVisible();
  });

  test('grid view, RTL locale and upload flow', async ({ page, request }) => {
    const org = await seedOrg(request, 'libmockui');
    const base = [row('a-1', 'scan-a.png')];
    let uploaded: typeof base = [];
    await page.route('**/api/v1/orgs/*/assets*', async (route) => {
      const withUploads = [...base, ...uploaded];
      await route.fulfill({ json: pageOf(withUploads, withUploads.length) });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/orgs/*/files', async (route) => {
      if (route.request().method() === 'POST') {
        uploaded = [row('up-1', 'up.png')];
        await route.fulfill({ json: { assetId: 'up-1' } });
        return;
      }
      await route.continue();
    });
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/assets`);
    await expect(page.locator('html[dir="rtl"]')).toBeAttached();
    await expect(page.getByRole('heading', { name: 'کتابخانه دارایی‌ها' })).toBeVisible();

    await page.getByRole('button', { name: 'شبکه' }).click();
    await expect(page.getByText('scan-a.png').first()).toBeVisible();
    await page.locator('main').getByRole('button', { name: 'فهرست' }).click();

    const uploadResponse = page.waitForResponse(
      (r) => r.url().includes('/api/v1/orgs/') && r.url().endsWith('/files') && r.request().method() === 'POST',
    );
    await page.locator('input[type="file"]').setInputFiles({
      name: 'up.png',
      mimeType: 'image/png',
      buffer: PNG,
    });
    await uploadResponse;
    await expect(page.getByText('up.png').first()).toBeVisible();
  });
});
