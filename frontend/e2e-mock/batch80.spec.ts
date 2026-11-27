// Batch80 mocked-interaction coverage: studio workflow integration.
// back navigation, unknown-asset error, compareId split deep link,
// asset-anchored review notes, assets page studio links, local notice.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

function tetraStl(name: string): { name: string; mimeType: string; buffer: Buffer } {
  const text = `solid ${name}
facet normal 0 0 1
outer loop
vertex 0 0 0
vertex 10 0 0
vertex 0 10 0
endloop
endfacet
endsolid ${name}`;
  return { name, mimeType: 'model/stl', buffer: Buffer.from(text, 'utf8') };
}

const CASE = {
  caseId: 'case-9', caseNumber: 'C-9001', status: 'Accepted', clinicName: 'Mock Clinic',
  patientRef: 'P-9', priority: 'Normal', dueDate: null, notes: null,
  assignedMembershipId: null, workflowVersion: 1, hasSnapshot: false,
  lineCount: 1, revisionCount: 0, createdAtUtc: '2026-10-01T10:00:00Z',
};

const ATTACHMENTS = [
  { assetId: 'va-1', fileName: 'v1.stl', contentType: 'model/stl', sizeBytes: 500, createdAtUtc: '2026-10-01T10:00:00Z', version: 1, supersedesAssetId: null },
  { assetId: 'va-2', fileName: 'v2.stl', contentType: 'model/stl', sizeBytes: 520, createdAtUtc: '2026-10-02T10:00:00Z', version: 2, supersedesAssetId: 'va-1' },
];

const ASSETS = {
  items: [
    { assetId: 'va-1', orgId: 'org-1', fileName: 'v1.stl', contentType: 'model/stl', sizeBytes: 500, sha256: 'abc', createdAtUtc: '2026-10-01T10:00:00Z', uploadedBy: 'm-1', version: 1, supersedesAssetId: null, caseIds: ['case-9'] },
  ],
  total: 1,
};

let noteId = 0;
let notes: { caseNoteId: string; authorMembershipId: string; body: string; createdAtUtc: string; kind: string; replyToNoteId: string | null; attachmentAssetId: string | null }[] = [];

async function mockStudio(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/cases/case-9', (route) => route.fulfill({ json: CASE }));
  await page.route('**/api/v1/cases/case-9/attachments', (route) => route.fulfill({ json: ATTACHMENTS }));
  await page.route('**/api/v1/cases/case-9/measurements*', async (route) => {
    if (route.request().method() === 'GET') await route.fulfill({ json: [] });
    else await route.continue();
  });
  await page.route('**/api/v1/cases/case-9/notes', async (route) => {
    if (route.request().method() === 'GET') {
      await route.fulfill({ json: notes });
      return;
    }
    const body = route.request().postDataJSON() as { body: string; kind: string; replyToNoteId: string | null; attachmentAssetId: string | null };
    noteId += 1;
    notes.push({ caseNoteId: `n-${noteId}`, authorMembershipId: 'm-1', body: body.body, createdAtUtc: '2026-10-03T10:00:00Z', kind: body.kind, replyToNoteId: body.replyToNoteId, attachmentAssetId: body.attachmentAssetId });
    await route.fulfill({ json: notes[notes.length - 1], status: 201 });
  });
  await page.route('**/api/v1/orgs/*/members', (route) =>
    route.fulfill({ json: [{ membershipId: 'm-1', userName: 'Tech' }] }));
  await page.route('**/api/v1/orgs/*/assets*', (route) => route.fulfill({ json: ASSETS }));
  await page.route('**/files/va-1/content', (route) =>
    route.fulfill({ body: tetraStl('v1.stl').buffer, contentType: 'model/stl' }));
  await page.route('**/files/va-2/content', (route) =>
    route.fulfill({ body: tetraStl('v2.stl').buffer, contentType: 'model/stl' }));
  await page.route('**/api/v1/orgs/*/cases*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
}

test.describe('batch80 studio workflow integration (mocked API)', () => {
  test('unknown asset deep link errors honestly, known asset loads with back nav', async ({ page, request }) => {
    const org = await seedOrg(request, 'b80dl');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockStudio(page);
    await loginUI(page, org.email, org.password);

    await page.goto(`/org/${org.orgId}/studio?caseId=case-9&assetId=nope`);
    await expect(page.getByText('not available on this case')).toBeVisible({ timeout: 15000 });

    await page.goto(`/org/${org.orgId}/studio?caseId=case-9&assetId=va-1`);
    await expect(page.getByRole('heading', { name: 'Model info' })).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('C-9001').first()).toBeVisible();
    await expect(page.getByRole('link', { name: 'Back to case' })).toHaveAttribute(
      'href', `/org/${org.orgId}/cases/case-9`);
  });

  test('compareId deep link loads both versions into split view', async ({ page, request }) => {
    const org = await seedOrg(request, 'b80cmp');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockStudio(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio?caseId=case-9&assetId=va-1&compareId=va-2`);

    await expect(page.getByText('v2.stl').first()).toBeVisible({ timeout: 30000 });
    // Split compare is active with both versions loaded.
    await expect(page.getByRole('button', { name: 'Side by side' })).toHaveAttribute('aria-pressed', 'true');
    const slots = page.getByLabel(/Compare: Model/);
    await expect(slots.nth(0)).toHaveValue('case:va-1', { timeout: 15000 });
    await expect(slots.nth(1)).toHaveValue('case:va-2');
  });

  test('asset-anchored review notes post and persist per model', async ({ page, request }) => {
    const org = await seedOrg(request, 'b80rev');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockStudio(page);
    notes = [];
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio?caseId=case-9&assetId=va-1`);
    await expect(page.getByRole('heading', { name: 'Model info' })).toBeVisible({ timeout: 15000 });

    await expect(page.getByText('No review notes on this model yet.')).toBeVisible();
    await page.getByLabel('Kind').selectOption('Decision');
    await page.getByLabel('Write a review note…').fill('Margin looks thin here');
    await page.getByRole('button', { name: 'Post note' }).click();
    await expect(page.getByText('Margin looks thin here')).toBeVisible({ timeout: 15000 });
    const note = page.locator('li', { hasText: 'Margin looks thin here' });
    await expect(note.getByText('Decision')).toBeVisible();

    // Reply threads under the note.
    await page.getByRole('button', { name: 'Reply' }).first().click();
    await page.getByLabel('Write a review note…').fill('Agreed — recheck');
    await page.getByRole('button', { name: 'Post note' }).click();
    await expect(page.getByText('Agreed — recheck')).toBeVisible({ timeout: 15000 });
  });

  test('assets page links parsable models into studio with case context', async ({ page, request }) => {
    const org = await seedOrg(request, 'b80assets');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockStudio(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/assets`);

    const row = page.locator('li', { has: page.getByText('v1.stl') }).first();
    const link = row.getByRole('link', { name: 'Open in Studio' });
    await expect(link).toHaveAttribute('href', `/org/${org.orgId}/studio?caseId=case-9&assetId=va-1`);
    await link.click();
    await expect(page.getByRole('heading', { name: 'Model info' })).toBeVisible({ timeout: 15000 });
  });

  test('local-only session warns that models do not persist', async ({ page, request }) => {
    const org = await seedOrg(request, 'b80local');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio`);

    const input = page.locator('input[type="file"]');
    await input.setInputFiles([tetraStl('loose.stl')]);
    await expect(page.getByText('loose.stl').first()).toBeVisible({ timeout: 30000 });
    await expect(page.getByText(/live only in this browser session/).first()).toBeVisible();
  });

  test('RTL locale renders translated studio chrome', async ({ page, request }) => {
    const org = await seedOrg(request, 'b80rtl');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
    await mockStudio(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio?caseId=case-9&assetId=va-1`);
    await expect(page.getByRole('heading', { name: 'مشخصات مدل' })).toBeVisible({ timeout: 15000 });
    await expect(page.getByRole('heading', { name: 'نماها' }).first()).toBeVisible();
    // RTL document direction is actually applied.
    expect(await page.evaluate(() => document.documentElement.dir)).toBe('rtl');
  });
});
