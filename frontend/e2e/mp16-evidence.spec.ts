// MP16 visual evidence. Real app, isolated Test stack, synthetic translated copy of
// the repository dental sample (clearly labeled) so the sampled distances are real.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';
import { mkdirSync, readFileSync } from 'node:fs';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const EVIDENCE = '../docs/product/model-comparison/evidence';
const SAMPLE = readFileSync('public/models/bodyParts3D-teeth.stl');
const START = Buffer.from(SAMPLE);

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Comparison evidence is captured in the desktop viewport, with an explicit mobile pass.');

/** Real binary STL with every vertex translated in X; attributes untouched. */
function translatedStl(source: Buffer, dx: number): Buffer {
  const out = Buffer.from(source);
  const triangles = out.readUInt32LE(80);
  for (let i = 0; i < triangles; i++) {
    const base = 84 + i * 50;
    for (let v = 0; v < 3; v++) {
      const offset = base + 12 + v * 12;
      out.writeFloatLE(out.readFloatLE(offset) + dx, offset);
    }
  }
  return out;
}

async function seed(request: import('@playwright/test').APIRequestContext, tag: string) {
  const s = await seedOrg(request, tag);
  const login = await loginWithRetry(request, { userOrEmail: s.email, password: s.password, organizationId: s.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${API}/orgs/${s.orgId}/clinics`, {
    headers: auth,
    data: { name: `MC Evidence ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${s.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `MC${String(Date.now()).slice(-6)}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 100, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${s.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `MP16-EV-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  await request.post(`${API}/cases/${caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${caseId}/accept`, { headers: auth });

  const upload = async (name: string, buffer: Buffer, supersedes?: string) => {
    const query = new URLSearchParams({ caseId });
    if (supersedes) query.set('supersedesAssetId', supersedes);
    const response = await request.post(`${API}/orgs/${s.orgId}/files?${query}`, {
      headers: auth,
      multipart: { file: { name, mimeType: 'model/stl', buffer } },
    });
    expect(response.ok()).toBeTruthy();
    return (await response.json()).assetId as string;
  };

  const v1 = await upload('mandible-v1.stl', START);
  const v2 = await upload('mandible-v2.stl', translatedStl(START, 0.35), v1);

  const brief1Response = await request.put(`${API}/cases/${caseId}/design`, {
    headers: auth,
    data: {
      objective: 'Verify occlusal contact before release.', constraints: 'Keep the prepared margin unchanged.',
      handoffNotes: null, sourceAssetId: v1, expectedRowVersion: null,
    },
  });
  expect(brief1Response.ok()).toBeTruthy();
  const brief1 = await brief1Response.json();
  const revision1Response = await request.post(`${API}/cases/${caseId}/design/revisions`, {
    headers: auth,
    data: { changeSummary: 'Initial design brief recorded for the mandible revision.', sourceAssetId: v1 },
  });
  expect(revision1Response.ok()).toBeTruthy();

  const brief2Response = await request.put(`${API}/cases/${caseId}/design`, {
    headers: auth,
    data: {
      objective: 'Verify occlusal contact and proximal clearance before release.',
      constraints: 'Keep the prepared margin unchanged; reduce proximal contact.',
      handoffNotes: 'Review the revised scan against the accepted margin.',
      sourceAssetId: v2, expectedRowVersion: brief1.rowVersion,
    },
  });
  expect(brief2Response.ok()).toBeTruthy();
  const revision2Response = await request.post(`${API}/cases/${caseId}/design/revisions`, {
    headers: auth,
    data: { changeSummary: 'Occlusal contact verified; proximal clearance constraint updated.', sourceAssetId: v2 },
  });
  expect(revision2Response.ok()).toBeTruthy();
  const revision2 = await revision2Response.json();

  const reviewResponse = await request.post(`${API}/cases/${caseId}/review-sessions`, {
    headers: auth,
    data: {
      assetId: v2, title: 'Revision 2 technical review',
      scope: 'Check the structured revision diff and geometry before handoff.',
      designRevisionId: revision2.revisionId, invitedMembershipIds: null,
    },
  });
  expect(reviewResponse.ok()).toBeTruthy();
  const measurement = await request.post(`${API}/cases/${caseId}/precision-measurements`, {
    headers: auth,
    data: {
      type: 'distance', assetId: v1, name: 'Arch span v1', note: 'Recorded on the previous scan.',
      featureKey: 'arch-span', tooth: '11',
      anchors: [{ x: -20, y: -150, z: 1450 }, { x: 20, y: -150, z: 1450 }],
    },
  });
  expect(measurement.ok()).toBeTruthy();

  return { s, auth, caseId, v1, v2 };
}

async function open(page: import('@playwright/test').Page, seeded: Awaited<ReturnType<typeof seed>>, lang = 'en') {
  await page.addInitScript((language) => localStorage.setItem('dl.lang', language), lang);
  await loginUI(page, seeded.s.email, seeded.s.password);
  await page.waitForURL(new RegExp(`/org/${seeded.s.orgId}`));
  await page.goto(`/org/${seeded.s.orgId}/assets/${seeded.v2}/compare`);
  await expect(page.getByRole('heading', { name: lang === 'fa' ? 'مقایسه مدل' : 'Model comparison' })).toBeVisible({ timeout: 15000 });
  await expect(page.getByLabel(lang === 'fa' ? 'نسخه مرجع' : 'Reference version')).toBeVisible({ timeout: 15000 });
}

async function run(page: import('@playwright/test').Page, seeded: Awaited<ReturnType<typeof seed>>, lang = 'en') {
  await page.getByLabel(lang === 'fa' ? 'نسخه مرجع' : 'Reference version').selectOption(seeded.v1);
  await page.getByRole('button', { name: lang === 'fa' ? 'اجرای مقایسه' : 'Run comparison' }).click();
  await expect(page.getByText(/^Completed/).first()).toBeVisible({ timeout: 30000 });
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 30000 });
  await page.waitForTimeout(2000);
}

test('mp16 evidence: file, structure, geometry, revisions, measurement continuity', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seeded = await seed(request, `mp16ev-${Date.now()}`);
  await open(page, seeded);
  await page.screenshot({ path: `${EVIDENCE}/mc-setup-desktop-en.png` });
  await run(page, seeded);
  await page.screenshot({ path: `${EVIDENCE}/mc-overview-desktop-en.png` });

  const canvas = page.locator('canvas').first();
  await canvas.scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/mc-dual-viewport-desktop-en.png` });

  await page.getByRole('button', { name: 'Geometry' }).click();
  await expect(page.getByText('Symmetric max (sampled)')).toBeVisible();
  await page.getByText('Symmetric max (sampled)').evaluate((el) => el.scrollIntoView({ block: 'center' }));
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/mc-geometry-desktop-en.png` });

  await page.getByRole('button', { name: 'Structure' }).click();
  await page.getByText('Topology', { exact: false }).first().scrollIntoViewIfNeeded();
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/mc-structure-desktop-en.png` });

  await page.getByRole('button', { name: 'Metadata' }).click();
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/mc-metadata-desktop-en.png` });

  await page.getByRole('button', { name: 'Revisions' }).click();
  await expect(page.getByText('Revision lineage')).toBeVisible();
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/mc-revisions-desktop-en.png` });
  await page.getByText('Structured revision comparison').scrollIntoViewIfNeeded();
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/mc-revision-diff-desktop-en.png` });

  await page.getByRole('button', { name: 'History' }).click();
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/mc-history-desktop-en.png` });

  // Persistence: reload, reopen the historical result, verify exact sources.
  await page.reload();
  await page.getByRole('button', { name: 'History' }).click();
  await page.getByRole('button', { name: /mandible-v1\.stl/ }).first().click();
  await expect(page.getByText('File identity').first()).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/mc-persisted-reopen-desktop-en.png` });
});

test('mp16 evidence: unit mismatch limitation and unsupported source', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seeded = await seed(request, `mp16lim-${Date.now()}`);
  const declared = await request.post(`${API}/cases/${seeded.caseId}/precision-measurements/unit-declaration`, {
    headers: seeded.auth, data: { assetId: seeded.v2, unit: 'mm', note: 'CAD export is millimetres.' },
  });
  expect(declared.ok()).toBeTruthy();
  await open(page, seeded);
  await run(page, seeded);
  await expect(page.getByText('Completed with limitations').first()).toBeVisible({ timeout: 20000 });
  await page.getByRole('button', { name: 'Geometry' }).click();
  await page.getByText('different unit contexts', { exact: false }).first().scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/mc-unit-limitation-desktop-en.png` });
});

test('mp16 evidence: Persian RTL and mobile review layout', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seeded = await seed(request, `mp16fa-${Date.now()}`);
  await open(page, seeded, 'fa');
  await page.screenshot({ path: `${EVIDENCE}/mc-setup-desktop-fa.png` });
  await page.getByLabel('نسخه مرجع').selectOption(seeded.v1);
  await page.getByRole('button', { name: 'اجرای مقایسه' }).click();
  await expect(page.getByText('تکمیل‌شده').first()).toBeVisible({ timeout: 30000 });
  await page.locator('canvas').first().scrollIntoViewIfNeeded();
  await page.waitForTimeout(2000);
  await page.screenshot({ path: `${EVIDENCE}/mc-dual-viewport-desktop-fa.png` });
  await page.getByRole('button', { name: 'هندسه' }).click();
  await expect(page.getByText(/حداکثر متقارن/).first()).toBeVisible();
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/mc-geometry-desktop-fa.png` });
  await page.getByRole('button', { name: 'بازبینی‌ها' }).click();
  await page.getByText('تبار بازبینی').scrollIntoViewIfNeeded();
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/mc-revisions-desktop-fa.png` });
  await page.getByText('مقایسه ساختاری بازبینی‌ها').scrollIntoViewIfNeeded();
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/mc-revision-diff-desktop-fa.png` });

  await page.setViewportSize({ width: 390, height: 844 });
  await page.getByRole('button', { name: 'تاریخچه' }).click();
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/mc-history-mobile-fa.png` });
});

test('mp16 evidence: assets entry point and design workspace entry', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seeded = await seed(request, `mp16entry-${Date.now()}`);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seeded.s.email, seeded.s.password);
  await page.waitForURL(new RegExp(`/org/${seeded.s.orgId}`));
  await page.goto(`/org/${seeded.s.orgId}/assets`);
  const link = page.getByRole('link', { name: 'Model comparison' }).first();
  await expect(link).toBeVisible({ timeout: 15000 });
  await page.screenshot({ path: `${EVIDENCE}/mc-assets-entry-en.png` });
  await page.goto(`/org/${seeded.s.orgId}/design/${seeded.caseId}`);
  await expect(page.getByRole('heading', { name: 'Restoration design' })).toBeVisible({ timeout: 15000 });
  await page.getByRole('tab', { name: 'Design canvas' }).click();
  await page.getByRole('link', { name: 'Model comparison' }).first().scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/mc-design-entry-en.png` });

  await page.goto(`/org/${seeded.s.orgId}/studio?caseId=${seeded.caseId}&assetId=${seeded.v2}`);
  await expect(page.getByRole('heading', { name: 'Digital Studio' })).toBeVisible({ timeout: 15000 });
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 20000 });
  const studioLink = page.getByRole('link', { name: /Model comparison/ }).first();
  await expect(studioLink).toBeVisible({ timeout: 20000 });
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.waitForTimeout(1200);
  await page.screenshot({ path: `${EVIDENCE}/mc-studio-entry-en.png` });
});
