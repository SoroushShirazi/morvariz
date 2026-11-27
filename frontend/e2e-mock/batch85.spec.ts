// Batch85 mocked: knowledge center directory + controlled-document lifecycle.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

let manufacturers: { manufacturerId: string; name: string; country: string | null; website: string | null; isActive: boolean; createdAtUtc: string }[] = [];
let doc: {
  docId: string; title: string; type: string; access: string; status: string;
  currentRevisionId: string | null; currentRevisionNumber: number | null; currentVerification: string | null;
};
let revisions: { revisionId: string; revisionNumber: number; verification: string; title: string; externalUrl: string; sourceType: string; reason: string | null; createdAtUtc: string }[] = [];

async function mockKnowledge(page: import('@playwright/test').Page) {
  manufacturers = [
    { manufacturerId: 'm-1', name: 'Ivoclar', country: 'Liechtenstein', website: 'https://www.ivoclar.com', isActive: true, createdAtUtc: '2026-10-01T10:00:00Z' },
  ];
  doc = { docId: 'd-1', title: 'Sintering Procedure', type: 'Procedure', access: 'Internal', status: 'Draft', currentRevisionId: 'r-1', currentRevisionNumber: 1, currentVerification: 'Unverified' };
  revisions = [
    { revisionId: 'r-1', revisionNumber: 1, verification: 'Unverified', title: 'Sintering Procedure', externalUrl: 'https://example.com/sinter', sourceType: 'Internal', reason: 'Initial capture', createdAtUtc: '2026-10-02T10:00:00Z' },
  ];
  await page.route('**/api/v1/orgs/*/knowledge/manufacturers*', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as { name: string; country?: string | null; website?: string | null } | null;
      const row = { manufacturerId: 'm-2', name: body?.name ?? 'NewCo', country: body?.country ?? null, website: body?.website ?? null, isActive: true, createdAtUtc: '2026-10-03T10:00:00Z' };
      manufacturers.push(row);
      await route.fulfill({ json: row, status: 201 });
      return;
    }
    const url = new URL(route.request().url());
    const q = (url.searchParams.get('q') ?? '').toLowerCase();
    await route.fulfill({ json: manufacturers.filter((m) => !q || m.name.toLowerCase().includes(q)) });
  });
  await page.route('**/api/v1/orgs/*/knowledge/manufacturers/*/products*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/knowledge/products*', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { productId: 'p-1' }, status: 201 });
      return;
    }
    await route.fulfill({ json: [] });
  });
  await page.route('**/api/v1/orgs/*/knowledge/verification-queue*', (route) =>
    route.fulfill({ json: doc.status === 'InReview' ? [{ ...doc }] : [] }));
  await page.route('**/api/v1/orgs/*/knowledge/search*', (route) =>
    route.fulfill({ json: { manufacturers: [], products: [], documents: [] } }));
  await page.route('**/knowledge/documents**', async (route) => {
    const url = route.request().url();
    const method = route.request().method();
    if (url.includes('/links')) {
      if (method === 'GET' || method === 'DELETE') {
        await route.fulfill({ json: method === 'GET' ? [] : {} });
      } else {
        await route.fulfill({ json: { linkId: 'l-1' }, status: 201 });
      }
      return;
    }
    if (url.includes('/revisions') && !url.includes('/knowledge/revisions/')) {
      const rev = { revisionId: 'r-2', revisionNumber: 2, verification: 'Unverified', title: doc.title, externalUrl: 'x', sourceType: 'Internal', reason: null, createdAtUtc: '2026-10-04T10:00:00Z' };
      revisions = [revisions[0], rev];
      doc = { ...doc, currentRevisionId: 'r-2', currentRevisionNumber: 2, currentVerification: 'Unverified', status: 'Draft' };
      await route.fulfill({ json: rev, status: 201 });
      return;
    }
    if (url.endsWith('/submit')) {
      doc = { ...doc, status: 'InReview', currentVerification: 'PendingVerification' };
      revisions = revisions.map((r) => ({ ...r, verification: 'PendingVerification' }));
      await route.fulfill({ json: { ...doc } });
      return;
    }
    if (url.endsWith('/approve')) {
      doc = { ...doc, status: 'Approved' };
      await route.fulfill({ json: { ...doc } });
      return;
    }
    if (url.endsWith('/release')) {
      doc = { ...doc, status: 'Released' };
      await route.fulfill({ json: { ...doc } });
      return;
    }
    if (url.endsWith('/request-changes') || url.endsWith('/archive') || url.endsWith('/supersede')) {
      doc = { ...doc, status: url.endsWith('/archive') ? 'Archived' : 'Draft' };
      await route.fulfill({ json: { ...doc } });
      return;
    }
    if (method === 'POST') {
      await route.fulfill({ json: { ...doc, docId: 'd-2' }, status: 201 });
      return;
    }
    if (url.endsWith('/documents') || url.includes('/documents?')) {
      await route.fulfill({ json: [{ ...doc }] });
      return;
    }
    await route.fulfill({ json: { doc: { ...doc }, revisions, currentSteps: [], links: [] } });
  });
  await page.route('**/api/v1/knowledge/revisions/*/verify', async (route) => {
    revisions = revisions.map((r) => ({ ...r, verification: 'Verified' }));
    doc = { ...doc, currentVerification: 'Verified' };
    await route.fulfill({ json: { ...revisions[0], verification: 'Verified' } });
  });
  await page.route('**/api/v1/knowledge/revisions/*/steps', async (route) => {
    if (route.request().method() === 'GET') {
      await route.fulfill({ json: [] });
      return;
    }
    await route.fulfill({ json: [{ stepId: 's-1', position: 1, text: 'Load tray' }] });
  });
  await page.route('**/api/v1/knowledge/manufacturers/*', async (route) => {
    if (route.request().method() === 'PUT') {
      await route.fulfill({ json: manufacturers[0] });
      return;
    }
    await route.fulfill({ json: manufacturers[0] });
  });
}

test.describe('batch85 knowledge center (mocked API)', () => {
  test('manufacturers list, search, and create', async ({ page, request }) => {
    const org = await seedOrg(request, 'b85m');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockKnowledge(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/knowledge`);
    await expect(page.getByRole('heading', { name: 'Knowledge' })).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('Ivoclar').first()).toBeVisible();
    await page.getByPlaceholder('Search manufacturers…').fill('ivoclar');
    await page.getByRole('button', { name: 'Search', exact: true }).click();
    await expect(page.getByText('Ivoclar').first()).toBeVisible();
    await page.getByLabel('Manufacturer name').fill('Vita');
    await page.getByRole('button', { name: 'Add manufacturer' }).click();
    await expect(page.getByText('Vita').first()).toBeVisible({ timeout: 15000 });
  });

  test('document lifecycle: submit, verify, approve, release', async ({ page, request }) => {
    const org = await seedOrg(request, 'b85d');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockKnowledge(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/knowledge`);
    await expect(page.getByRole('heading', { name: 'Knowledge' })).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Documents' }).click();
    await expect(page.getByText('Sintering Procedure').first()).toBeVisible({ timeout: 15000 });
    await page.getByText('Sintering Procedure').first().click();
    await expect(page.getByText('r1').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Submit for review' }).click();
    await expect(page.getByText('InReview').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Verify' }).first().click();
    await expect(page.getByText('Verified').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Approve' }).click();
    await expect(page.getByText('Approved').first()).toBeVisible({ timeout: 15000 });
    await page.locator('main').getByRole('button', { name: 'Release' }).click();
    await expect(page.getByText('Released').first()).toBeVisible({ timeout: 15000 });
  });
});
