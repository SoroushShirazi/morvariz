// MP14 visual evidence. Real BodyParts3D sample (repo fixture, CC-BY-SA-2.1-jp)
// and synthetic corrupt/unsupported fixtures; Test stack only.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';
import { readFileSync } from 'node:fs';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const EVIDENCE = '../docs/product/mesh-intelligence/evidence';
const TEETH = readFileSync('public/models/bodyParts3D-teeth.stl');

async function auth(request: import('@playwright/test').APIRequestContext, tag: string) {
  const s = await seedOrg(request, tag);
  const login = await loginWithRetry(request, { userOrEmail: s.email, password: s.password, organizationId: s.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  return { s, auth: { Authorization: `Bearer ${token}` } };
}

async function upload(
  request: import('@playwright/test').APIRequestContext,
  orgId: string, headers: { Authorization: string },
  name: string, mimeType: string, buffer: Buffer, supersedes?: string,
) {
  const qs = supersedes ? `?supersedesAssetId=${supersedes}` : '';
  const res = await request.post(`${API}/orgs/${orgId}/files${qs}`, {
    headers, multipart: { file: { name, mimeType, buffer } },
  });
  expect(res.ok()).toBeTruthy();
  return (await res.json()).assetId as string;
}

async function analyze(request: import('@playwright/test').APIRequestContext, headers: { Authorization: string }, assetId: string) {
  const res = await request.post(`${API}/assets/${assetId}/mesh-analysis`, { headers });
  expect(res.ok()).toBeTruthy();
  return res.json();
}

async function open(page: import('@playwright/test').Page, orgId: string, assetId: string, email: string, password: string, lang = 'en') {
  await page.addInitScript((language) => localStorage.setItem('dl.lang', language), lang);
  await loginUI(page, email, password);
  await page.waitForURL(new RegExp(`/org/${orgId}`));
  await page.goto(`/org/${orgId}/assets/${assetId}/intelligence`);
  await expect(page.getByRole('heading', { name: lang === 'fa' ? 'هوش مش' : 'Mesh intelligence' })).toBeVisible({ timeout: 15000 });
}

test('mp14 evidence: real mesh analysis areas', async ({ page, request }) => {
  const { s, auth: headers } = await auth(request, `mp14ev-${Date.now()}`);
  const v1 = await upload(request, s.orgId, headers, 'bodyParts3D-teeth.stl', 'model/stl', TEETH);
  await analyze(request, headers, v1);
  const v2Bytes = Buffer.from(TEETH);
  v2Bytes[0] = 0x58; // valid binary STL, different header/hash
  const v2 = await upload(request, s.orgId, headers, 'bodyParts3D-teeth-v2.stl', 'model/stl', v2Bytes, v1);
  await analyze(request, headers, v2);

  await open(page, s.orgId, v1, s.email, s.password);
  await expect(page.getByText('Completed', { exact: true }).first()).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/mi-overview-desktop-en.png` });

  await page.getByRole('tab', { name: 'Geometry' }).click();
  await expect(page.getByText('coordinate units').first()).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/mi-geometry-desktop-en.png` });

  await page.getByRole('tab', { name: 'Findings' }).click();
  await expect(page.getByText('Findings').first()).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/mi-findings-desktop-en.png` });

  await page.getByRole('tab', { name: 'Metadata' }).click();
  await page.screenshot({ path: `${EVIDENCE}/mi-metadata-desktop-en.png` });

  await page.getByRole('tab', { name: 'Versions' }).click();
  await page.getByLabel('Base version').selectOption(v1);
  await page.getByLabel('Compare with').selectOption(v2);
  await expect(page.getByText('39,728').first()).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/mi-versions-desktop-en.png` });
});

test('mp14 evidence: unsupported and failed states', async ({ page, request }) => {
  const { s, auth: headers } = await auth(request, `mp14bad-${Date.now()}`);
  const text = await upload(request, s.orgId, headers, 'notes.txt', 'text/plain', Buffer.from('not a mesh'));
  await analyze(request, headers, text);
  await open(page, s.orgId, text, s.email, s.password);
  await expect(page.getByText('Unsupported', { exact: true }).first()).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/mi-unsupported-desktop-en.png` });

  const bad = await upload(request, s.orgId, headers, 'broken.stl', 'model/stl', Buffer.from('solid broken\nfacet normal 0 0 1\nouter loop\nvertex 1 2\nendloop\nendfacet\nendsolid broken\n'));
  await analyze(request, headers, bad);
  await page.goto(`/org/${s.orgId}/assets/${bad}/intelligence`);
  await expect(page.getByText('Failed', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  await page.screenshot({ path: `${EVIDENCE}/mi-failed-desktop-en.png` });
});

test('mp14 evidence: safe derived geometry', async ({ page, request }) => {
  const { s, auth: headers } = await auth(request, `mp14der-${Date.now()}`);
  const degen = Buffer.from(`solid degen
facet normal 0 0 1
outer loop
vertex 0 0 0
vertex 1 0 0
vertex 0 1 0
endloop
endfacet
facet normal 0 0 0
outer loop
vertex 0 0 0
vertex 0 0 0
vertex 0 1 0
endloop
endfacet
endsolid degen
`, 'utf8');
  const asset = await upload(request, s.orgId, headers, 'degenerate.stl', 'model/stl', degen);
  const analysis = await analyze(request, headers, asset);
  expect(analysis.metrics.degenerateTriangleCount).toBe(1);

  await open(page, s.orgId, asset, s.email, s.password);
  await page.getByRole('tab', { name: 'Geometry' }).click();
  await page.getByText('Derived geometry').scrollIntoViewIfNeeded();
  await page.getByRole('button', { name: 'Remove degenerate triangles' }).click();
  await expect(page.getByText('A new STL version will be created with degenerate triangles removed.')).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/mi-derived-confirm-desktop-en.png` });

  await page.getByRole('button', { name: 'Create derived version' }).click();
  await expect(page.getByText('Derived version created:', { exact: false })).toBeVisible();
  await page.getByText('Derived version created:').scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/mi-derived-desktop-en.png` });
});

test('mp14 evidence: FA, tablet, mobile', async ({ page, request }) => {
  const { s, auth: headers } = await auth(request, `mp14loc-${Date.now()}`);
  const asset = await upload(request, s.orgId, headers, 'bodyParts3D-teeth.stl', 'model/stl', TEETH);
  await analyze(request, headers, asset);

  await open(page, s.orgId, asset, s.email, s.password, 'fa');
  await page.getByRole('tab', { name: 'هندسه' }).click();
  await page.screenshot({ path: `${EVIDENCE}/mi-geometry-desktop-fa.png` });

  await page.setViewportSize({ width: 1180, height: 820 });
  await page.getByRole('tab', { name: 'نمای کلی' }).click();
  await page.screenshot({ path: `${EVIDENCE}/mi-overview-tablet-fa.png` });

  await page.setViewportSize({ width: 390, height: 844 });
  await page.getByRole('tab', { name: 'نمای کلی' }).click();
  await page.screenshot({ path: `${EVIDENCE}/mi-overview-mobile-fa.png` });
});
