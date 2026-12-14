// MP14 real E2E: authorized asset -> persisted analysis -> metrics/findings ->
// human review -> reload -> version staleness -> unsupported format.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

const STL = Buffer.from(`solid quad
facet normal 0 0 1
outer loop
vertex 0 0 0
vertex 1 0 0
vertex 0 1 0
endloop
endfacet
facet normal 0 0 1
outer loop
vertex 1 0 0
vertex 1 1 0
vertex 0 1 0
endloop
endfacet
endsolid quad
`, 'utf8');

async function seed(request: import('@playwright/test').APIRequestContext, tag: string) {
  const s = await seedOrg(request, tag);
  const login = await loginWithRetry(request, { userOrEmail: s.email, password: s.password, organizationId: s.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const up = await request.post(`${API}/orgs/${s.orgId}/files`, {
    headers: auth,
    multipart: { file: { name: 'quad.stl', mimeType: 'model/stl', buffer: STL } },
  });
  const asset = await up.json();
  return { s, auth, assetId: asset.assetId as string };
}

async function open(page: import('@playwright/test').Page, seeded: Awaited<ReturnType<typeof seed>>) {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seeded.s.email, seeded.s.password);
  await page.waitForURL(new RegExp(`/org/${seeded.s.orgId}`));
  await page.goto(`/org/${seeded.s.orgId}/assets/${seeded.assetId}/intelligence`);
  await expect(page.getByRole('heading', { name: 'Mesh intelligence' })).toBeVisible({ timeout: 15000 });
}

test('analysis runs from the real asset, persists metrics/findings, and survives reload', async ({ page, request }) => {
  const seeded = await seed(request, `mp14a-${Date.now()}`);
  await open(page, seeded);
  await expect(page.getByText('No analysis recorded for this asset version.')).toBeVisible();
  await page.getByRole('button', { name: 'Analyze mesh' }).first().click();
  await expect(page.getByText('Completed', { exact: true }).first()).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('2').first()).toBeVisible();
  await expect(page.getByText("The source format doesn't declare trustworthy units")).toBeVisible();

  await page.getByRole('tab', { name: 'Geometry' }).click();
  await expect(page.getByText("Self-intersection detection isn't implemented", { exact: false })).toBeVisible();
  await expect(page.getByText("Volume isn't reported", { exact: false }).first()).toBeVisible();
  await expect(page.getByText('coordinate units').first()).toBeVisible();

  await page.getByRole('tab', { name: 'Findings' }).click();
  await expect(page.getByText('Open boundary edges')).toBeVisible();
  await page.getByRole('button', { name: 'Review', exact: true }).first().click();
  await page.getByLabel('Review note').fill('Open scan boundary is intentional for this fixture.');
  await page.getByRole('button', { name: 'Save review' }).click();
  await expect(page.getByText('Acknowledged').first()).toBeVisible();
  await expect(page.getByText('Open scan boundary is intentional for this fixture.')).toBeVisible();

  // Viewer loads the same authorized asset through the existing API.
  await page.getByRole('tab', { name: 'Overview' }).click();
  await expect(page.locator('canvas')).toBeVisible({ timeout: 15000 });

  // Reload: persisted analysis and human disposition come back; re-run reuses it.
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Mesh intelligence' })).toBeVisible();
  await expect(page.getByText('Completed', { exact: true }).first()).toBeVisible();
  await page.getByRole('button', { name: 'Analyze again' }).click();
  await expect(page.getByText('Completed', { exact: true }).first()).toBeVisible();
  await page.getByRole('tab', { name: 'Findings' }).click();
  await expect(page.getByText('Open scan boundary is intentional for this fixture.')).toBeVisible();

  // New version marks the old analysis stale.
  const up2 = await request.post(`${API}/orgs/${seeded.s.orgId}/files?supersedesAssetId=${seeded.assetId}`, {
    headers: seeded.auth,
    multipart: { file: { name: 'quad-v2.stl', mimeType: 'model/stl', buffer: Buffer.concat([STL, Buffer.from('\n')]) } },
  });
  expect(up2.ok()).toBeTruthy();
  await page.reload();
  await expect(page.getByText('Stale:', { exact: false }).first()).toBeVisible();
});

test('safe derived geometry creates a new version and preserves the source', async ({ page, request }) => {
  const s = await seedOrg(request, `mp14c-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: s.email, password: s.password, organizationId: s.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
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
  const up = await request.post(`${API}/orgs/${s.orgId}/files`, {
    headers: auth,
    multipart: { file: { name: 'degen.stl', mimeType: 'model/stl', buffer: degen } },
  });
  const asset = await up.json();

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, s.email, s.password);
  await page.waitForURL(new RegExp(`/org/${s.orgId}`));
  await page.goto(`/org/${s.orgId}/assets/${asset.assetId}/intelligence`);
  await page.getByRole('button', { name: 'Analyze mesh' }).first().click();
  await expect(page.getByText('Completed', { exact: true }).first()).toBeVisible({ timeout: 20000 });
  await page.getByRole('tab', { name: 'Geometry' }).click();
  await expect(page.getByText('Degenerate triangles: 1.', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Remove degenerate triangles' }).click();
  await expect(page.getByText('A new STL version will be created with degenerate triangles removed.')).toBeVisible();
  await page.getByRole('button', { name: 'Create derived version' }).click();
  await expect(page.getByText('Derived version created:', { exact: false })).toBeVisible({ timeout: 20000 });
  await expect(page.getByRole('link', { name: 'v2', exact: true })).toBeVisible();

  const history = await request.get(`${API}/assets/${asset.assetId}/mesh-analysis`, { headers: auth });
  expect(history.ok()).toBeTruthy();
  const body = await history.json();
  expect(body.versions.length).toBe(2);
  expect(body.versions[1].supersedesAssetId).toBe(asset.assetId);
  expect(body.versions[1].version).toBe(2);

  await page.getByRole('link', { name: 'v2', exact: true }).click();
  await expect(page).toHaveURL(new RegExp(`/assets/${body.versions[1].assetId}/intelligence`));
  await expect(page.getByRole('heading', { name: 'Mesh intelligence' })).toBeVisible();
});

test('unsupported server-analysis format is stated honestly', async ({ page, request }) => {
  const s = await seedOrg(request, `mp14b-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: s.email, password: s.password, organizationId: s.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const up = await request.post(`${API}/orgs/${s.orgId}/files`, {
    headers: auth,
    multipart: { file: { name: 'notes.txt', mimeType: 'text/plain', buffer: Buffer.from('not a mesh') } },
  });
  const asset = await up.json();
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, s.email, s.password);
  await page.waitForURL(new RegExp(`/org/${s.orgId}`));
  await page.goto(`/org/${s.orgId}/assets/${asset.assetId}/intelligence`);
  await page.getByRole('button', { name: 'Analyze mesh' }).first().click();
  await expect(page.getByText('Unsupported', { exact: true }).first()).toBeVisible({ timeout: 20000 });
  await expect(page.getByText("The server analyzer doesn't support this file format. Viewing may still be available.")).toBeVisible();
  await page.getByRole('tab', { name: 'Geometry' }).click();
  await expect(page.getByText('No geometric metrics were produced for this record.')).toBeVisible();
});
