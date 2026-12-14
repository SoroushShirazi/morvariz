// MP27 evidence: real browser journey over the authorized knowledge assistant.
// Fixtures are synthetic PDFs/controlled steps created through the real API in
// an isolated test database. No external model, OCR or network feed is used.

import { expect, test } from './error-telemetry';
import { mkdirSync } from 'node:fs';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/knowledge-assistant';

if (!API || !DB) {
  throw new Error('Set E2E_API_URL and E2E_DB_NAME to an isolated API and test database.');
}
if (!/test/i.test(DB)) {
  throw new Error(`Refusing to run MP27 evidence against non-test database '${DB}'.`);
}

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(720, 520);
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/${file}` });
}

async function shotElement(page: import('@playwright/test').Page, file: string) {
  const node = page.getByTestId('ka-citation-resolution');
  await node.scrollIntoViewIfNeeded();
  await page.waitForTimeout(200);
  await node.screenshot({ path: `${EVIDENCE}/${file}` });
}

async function reveal(
  page: import('@playwright/test').Page,
  locator: import('@playwright/test').Locator,
) {
  await locator.evaluate((el) => {
    const top = el.getBoundingClientRect().top + window.scrollY - 72;
    window.scrollTo(0, Math.max(0, top));
  });
  await page.waitForTimeout(300);
}

function pdf(lines: string[]): Buffer {
  const escape = (s: string) => s.replace(/\\/g, '\\\\').replace(/\(/g, '\\(').replace(/\)/g, '\\)');
  const stream = `BT /F1 12 Tf 72 720 Td ${lines.map((line, i) => `${i ? '0 -16 Td ' : ''}(${escape(line)}) Tj`).join(' ')} ET`;
  const objects = [
    '<< /Type /Catalog /Pages 2 0 R >>',
    '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
    '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>',
    `<< /Length ${Buffer.byteLength(stream, 'ascii')} >>\nstream\n${stream}\nendstream`,
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',
  ];
  let body = '%PDF-1.4\n';
  const offsets: number[] = [0];
  objects.forEach((obj, i) => {
    offsets.push(Buffer.byteLength(body, 'ascii'));
    body += `${i + 1} 0 obj\n${obj}\nendobj\n`;
  });
  const xref = Buffer.byteLength(body, 'ascii');
  body += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n`;
  for (let i = 1; i <= objects.length; i++) body += `${String(offsets[i]).padStart(10, '0')} 00000 n \n`;
  body += `trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF\n`;
  return Buffer.from(body, 'ascii');
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Knowledge evidence is captured on desktop with an explicit mobile/RTL pass.');
test.setTimeout(900_000);

test('mp27 evidence: source search, evidence answer, citations, conflicts, compare, feedback, mobile and RTL', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const tag = `${Date.now()}`;
  const seed = await seedOrg(request, `mp27-${tag}`);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId,
  });
  const body = await login.json() as {
    tokens: { accessToken: string };
    memberships: { membershipId: string }[];
  };
  const auth = { Authorization: `Bearer ${body.tokens.accessToken}` };
  const membershipId = body.memberships[0].membershipId;

  async function api<T>(method: string, url: string, data?: unknown): Promise<T> {
    const response = await request.fetch(`${API}${url}`, {
      method,
      headers: { ...auth, 'Content-Type': 'application/json' },
      data: data === undefined ? undefined : JSON.stringify(data),
    });
    const text = await response.text();
    if (!response.ok()) throw new Error(`${method} ${url} -> ${response.status()}: ${text.slice(0, 400)}`);
    return (text ? JSON.parse(text) : {}) as T;
  }

  async function upload(name: string, lines: string[]) {
    const response = await request.post(`${API}/orgs/${seed.orgId}/documents`, {
      headers: auth,
      multipart: {
        file: { name, mimeType: 'application/pdf', buffer: pdf(lines) },
      },
    });
    const text = await response.text();
    if (!response.ok()) throw new Error(`upload ${name} -> ${response.status()}: ${text.slice(0, 300)}`);
    const created = JSON.parse(text) as { document: { documentId: string } };
    return created.document.documentId;
  }

  async function waitProcessed(documentId: string) {
    for (let i = 0; i < 60; i++) {
      const detail = await api<{ document: { processingState: string } }>(
        'GET', `/documents/${documentId}`);
      if (['Completed', 'Partial', 'Failed', 'Unsupported'].includes(detail.document.processingState)) return;
      await page.waitForTimeout(500);
    }
    throw new Error(`document ${documentId} did not finish processing`);
  }

  const baseLines = [
    'Instructions for use — zirconia crown',
    'Document No: DOC-ZR-100',
    'Revision: 3',
    'Manufacturer: Acme Dental',
    'Product Name: Zirconia Crown',
    'Sintering temperature: 1450 C for 2 hours.',
  ];
  const verifiedDoc = await upload('zirconia-ifu-r3.pdf', [
    ...baseLines,
    'Warning: allow the furnace to cool before removing the crown.',
  ]);
  await waitProcessed(verifiedDoc);
  const verified = await api('POST', `/documents/${verifiedDoc}/verify`, {
    decision: 'Verified', note: 'Synthetic source identity check', scope: 'document-identity',
  });
  expect(verified).toBeTruthy();

  const newerDoc = await upload('zirconia-ifu-r4.pdf', [
    'Instructions for use — zirconia crown',
    'Document No: DOC-ZR-100',
    'Revision: 4',
    'Manufacturer: Acme Dental',
    'Product Name: Zirconia Crown',
    'Sintering temperature: 1500 C for 3 hours.',
    'This revision is uploaded for a conflict fixture and is not verified.',
  ]);
  await waitProcessed(newerDoc);

  const techDoc = await api<{ docId: string }>('POST', `/orgs/${seed.orgId}/knowledge/documents`, {
    title: `Sintering procedure ${tag.slice(-5)}`,
    type: 'Procedure', access: 'Internal', supersedesDocId: null,
  });
  const revision = await api<{ revisionId: string }>(
    'POST', `/knowledge/documents/${techDoc.docId}/revisions`, {
      assetId: null, externalUrl: 'https://example.invalid/sintering-procedure',
      sourceType: 'OfficialManufacturer', sourceUrl: null,
      publicationDate: '2026-01-10', language: 'en', licenseNote: null, reason: 'Synthetic E2E evidence',
    });
  await api('PUT', `/knowledge/revisions/${revision.revisionId}/steps`, {
    steps: [
      'Sintering temperature: 1450 C for 2 hours.',
      'Allow the furnace to cool before removal.',
    ],
  });
  await api('POST', `/knowledge/documents/${techDoc.docId}/submit`, { reviewerMembershipId: membershipId });
  await api('POST', `/knowledge/revisions/${revision.revisionId}/verify`, { decision: 'Verified' });
  await api('POST', `/knowledge/documents/${techDoc.docId}/approve`);
  await api('POST', `/knowledge/documents/${techDoc.docId}/release`);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/knowledge-assistant`);
  await expect(page.getByRole('heading', { level: 1, name: 'Technical knowledge assistant' }))
    .toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Read-only:', { exact: false })).toBeVisible();
  await shot(page, 'ka-overview-en.png');

  const nav = page.getByRole('link', { name: 'Knowledge assistant', exact: true }).last();
  await nav.scrollIntoViewIfNeeded();
  await expect(nav).toBeVisible();
  await shot(page, 'ka-nav-en.png');

  const question = page.getByLabel('Question or search term');
  await question.fill('What does the document state about sintering temperature?');
  await page.getByRole('button', { name: 'Search sources' }).click();
  await expect(page.getByText('Sources found')).toBeVisible();
  await expect(page.getByText('zirconia-ifu-r3', { exact: false }).first()).toBeVisible();
  await page.getByRole('heading', { name: 'Sources found' }).scrollIntoViewIfNeeded();
  await reveal(page, page.getByRole('heading', { name: 'Sources found' }));
  await shot(page, 'ka-search-en.png');

  await page.getByRole('button', { name: 'Evidence answer' }).click();
  await expect(page.getByText('Partially supported')).toBeVisible({ timeout: 30000 });
  await expect(page.getByText('Differences requiring review')).toBeVisible();
  await reveal(page, page.getByRole('heading', { name: 'Evidence answer' }));
  await shot(page, 'ka-answer-en.png');

  await page.getByRole('button', { name: 'Citation', exact: true }).first().click();
  await expect(page.getByTestId('ka-citation-resolution')).toBeVisible({ timeout: 20000 });
  await shotElement(page, 'ka-citation-en.png');

  await reveal(page, page.getByRole('heading', { name: 'Evidence and citations' }));
  await shot(page, 'ka-evidence-en.png');

  // Feedback is persisted through the real endpoint; it never changes the source.
  await page.getByRole('heading', { name: 'Feedback on this answer' }).scrollIntoViewIfNeeded();
  await page.getByLabel('Comment (optional)').fill('Checked against the verified revision.');
  await page.getByRole('button', { name: 'Submit feedback' }).click();
  await expect(page.getByText('Feedback recorded.')).toBeVisible();
  await reveal(page, page.getByRole('heading', { name: 'Feedback on this answer' }));
  await shot(page, 'ka-feedback-en.png');

  // Compare the verified and unverified revisions (textual diff, not approval).
  await page.getByLabel('First document').selectOption({ index: 1 });
  await page.getByLabel('Second document').selectOption({ index: 2 });
  await page.getByRole('button', { name: 'Compare', exact: true }).click();
  await expect(page.getByText('Field differences')).toBeVisible({ timeout: 20000 });
  await reveal(page, page.getByText('Field differences'));
  await shot(page, 'ka-compare-en.png');

  // Honest no-evidence state: no answer is invented.
  await page.getByRole('button', { name: 'Clear' }).click();
  await question.fill('unobtainium quasar protocol');
  await page.getByRole('button', { name: 'Evidence answer' }).click();
  await expect(page.getByText('Insufficient evidence')).toBeVisible({ timeout: 30000 });
  await reveal(page, page.getByText('Insufficient evidence'));
  await shot(page, 'ka-insufficient-en.png');

  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seed.orgId}/knowledge-assistant`);
  await expect(page.getByRole('heading', { level: 1, name: 'Technical knowledge assistant' }))
    .toBeVisible({ timeout: 20000 });
  await page.getByLabel('Question or search term').scrollIntoViewIfNeeded();
  await shot(page, 'ka-mobile-en.png');

  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto(`/org/${seed.orgId}/knowledge-assistant`);
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: 'دستیار دانش فنی' }))
    .toBeVisible({ timeout: 20000 });
  await shot(page, 'ka-rtl-fa.png');
});
