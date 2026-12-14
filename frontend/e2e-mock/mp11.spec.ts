// MP11: real case → real STL upload → Studio deep link → in-browser render.
// Uses the isolated Test backend (seedOrg + API) and the :5190 web app.
// The mesh is a synthesized 20x20 calibration grid (800 triangles) built in-test:
// clearly visible when fitted, unmistakably synthetic (never patient data).
import { expect, test } from '../e2e/error-telemetry';
import { loginUI, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

function gridStl(n = 20, size = 20): Buffer {
  const tris: number[][] = [];
  const step = size / n;
  for (let i = 0; i < n; i++) for (let j = 0; j < n; j++) {
    const x0 = i * step, y0 = j * step, x1 = x0 + step, y1 = y0 + step;
    tris.push([x0, y0, 0, x1, y0, 0, x1, y1, 0]);
    tris.push([x0, y0, 0, x1, y1, 0, x0, y1, 0]);
  }
  const buf = Buffer.alloc(84 + tris.length * 50);
  buf.write('MP11 workbench verification grid', 0);
  buf.writeUInt32LE(tris.length, 80);
  let o = 84;
  for (const t of tris) {
    buf.writeFloatLE(0, o); buf.writeFloatLE(0, o + 4); buf.writeFloatLE(1, o + 8); o += 12;
    for (const v of t) { buf.writeFloatLE(v, o); o += 4; }
    buf.writeUInt16LE(0, o); o += 2;
  }
  return buf;
}

async function ownerToken(request: any, email: string, password: string): Promise<string> {
  const r = await request.post(`${API}/auth/login`, { data: { userOrEmail: email, password } });
  if (!r.ok()) throw new Error(`login → ${r.status()}: ${(await r.text()).slice(0, 200)}`);
  return ((await r.json()).tokens as { accessToken: string }).accessToken;
}
async function apiAuthed(request: any, token: string, method: string, url: string, data?: unknown): Promise<any> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 200)}`);
  const t = await r.text();
  return t ? JSON.parse(t) : {};
}

async function seedCaseWithMesh(request: any, tag: string, fileName: string, buffer: Buffer, mime: string) {
  const org = await seedOrg(request, tag);
  const tok = await ownerToken(request, org.email, org.password);
  const stamp = Date.now() % 100000;
  const clinic = await apiAuthed(request, tok, 'POST', `/orgs/${org.orgId}/clinics`, { name: `WB Clinic ${stamp}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null });
  const item = await apiAuthed(request, tok, 'POST', `/orgs/${org.orgId}/catalog/items`, { code: `WB${stamp}`, name: 'WB Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null });
  const created = await apiAuthed(request, tok, 'POST', `/orgs/${org.orgId}/cases`, { clinicId: clinic.clinicId, dentistId: null, patientRef: `WB-${stamp}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] });
  const up = await request.fetch(`${API}/orgs/${org.orgId}/files?caseId=${created.caseId}`, {
    method: 'POST',
    headers: { Authorization: `Bearer ${tok}` },
    multipart: { file: { name: fileName, mimeType: mime, buffer } },
  });
  if (!up.ok()) throw new Error(`upload → ${up.status()}: ${(await up.text()).slice(0, 300)}`);
  const asset = await up.json();
  return { org, caseId: created.caseId as string, assetId: asset.assetId as string };
}

async function openStudio(page: any, orgId: string, caseId: string, assetId: string) {
  await page.goto(`/org/${orgId}/studio?caseId=${caseId}&assetId=${assetId}`);
  await expect(page.locator('main')).toBeVisible({ timeout: 20000 });
}

test.describe.serial('mp11 digital dental workbench (real case → real render)', () => {
  test('EN desktop: case context, authorized asset, fitted mesh, camera preset', async ({ page, request }) => {
    const { org, caseId, assetId } = await seedCaseWithMesh(request, 'mp11a', 'arch-grid.stl', gridStl(), 'model/stl');
    await page.addInitScript(() => { localStorage.setItem('dl.lang', 'en'); localStorage.setItem('dl.theme', 'light'); });
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await openStudio(page, org.orgId, caseId, assetId);
    // Case context bar identifies the real case.
    await expect(page.getByTestId('studio-case-context')).toBeVisible({ timeout: 20000 });
    await expect(page.getByTestId('studio-case-context')).toContainText('WB-');
    // The uploaded asset loads: explorer row + 800-triangle preflight metadata.
    await expect(page.getByText('arch-grid.stl').first()).toBeVisible({ timeout: 20000 });
    await expect(page.getByText(/800.*triangles/i).first()).toBeVisible({ timeout: 20000 });
    // A WebGL canvas is mounted and the model is selectable/visible.
    await expect(page.locator('canvas').first()).toBeVisible({ timeout: 20000 });
    // Camera preset + fit controls work (no errors surface).
    await page.getByRole('button', { name: /front/i }).first().click();
    await page.waitForTimeout(400);
    await expect(page.locator('main')).toContainText('arch-grid.stl');
  });

  test('unsupported file degrades honestly (no fake preview)', async ({ page, request }) => {
    const { org, caseId, assetId } = await seedCaseWithMesh(request, 'mp11u', 'notes.txt', Buffer.from('clinical note, not a mesh', 'utf8'), 'text/plain');
    await page.addInitScript(() => { localStorage.setItem('dl.lang', 'en'); localStorage.setItem('dl.theme', 'light'); });
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await openStudio(page, org.orgId, caseId, assetId);
    await expect(page.getByTestId('studio-case-context')).toBeVisible({ timeout: 20000 });
    // The txt asset is listed as a file but never rendered as a model.
    await expect(page.getByText('notes.txt').first()).toBeVisible({ timeout: 20000 });
    await expect(page.getByText(/is not a 3D model/i).first()).toBeVisible({ timeout: 20000 });
    await expect(page.locator('canvas')).toHaveCount(0);
  });

  test('empty case shows the honest studio-empty state', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp11e');
    const tok = await ownerToken(request, org.email, org.password);
    const stamp = Date.now() % 100000;
    const clinic = await apiAuthed(request, tok, 'POST', `/orgs/${org.orgId}/clinics`, { name: `WB Empty ${stamp}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null });
    const item = await apiAuthed(request, tok, 'POST', `/orgs/${org.orgId}/catalog/items`, { code: `WE${stamp}`, name: 'WE Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null });
    const created = await apiAuthed(request, tok, 'POST', `/orgs/${org.orgId}/cases`, { clinicId: clinic.clinicId, dentistId: null, patientRef: `WE-${stamp}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] });
    await page.addInitScript(() => { localStorage.setItem('dl.lang', 'en'); localStorage.setItem('dl.theme', 'light'); });
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio?caseId=${created.caseId}`);
    await expect(page.locator('main')).toBeVisible({ timeout: 20000 });
    await expect(page.getByTestId('studio-case-context')).toBeVisible({ timeout: 20000 });
    await expect(page.locator('canvas')).toHaveCount(0);
  });

  test('mobile 390: FA RTL and EN LTR studio have no page overflow', async ({ page, request }) => {
    const { org, caseId, assetId } = await seedCaseWithMesh(request, 'mp11fa', 'arch-grid-fa.stl', gridStl(), 'model/stl');
    await page.addInitScript(() => {
      if (localStorage.getItem('dl.lang') === null) localStorage.setItem('dl.lang', 'fa');
      if (localStorage.getItem('dl.theme') === null) localStorage.setItem('dl.theme', 'light');
    });
    await page.setViewportSize({ width: 390, height: 844 });
    await loginUI(page, org.email, org.password);
    await openStudio(page, org.orgId, caseId, assetId);
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
    await expect(page.getByTestId('studio-case-context')).toBeVisible({ timeout: 20000 });
    await expect(page.getByText('arch-grid-fa.stl').first()).toBeVisible({ timeout: 20000 });
    await expect(page.locator('canvas').first()).toBeVisible({ timeout: 20000 });
    const overflowRtl = await page.evaluate(() => ({ sw: document.documentElement.scrollWidth, iw: window.innerWidth }));
    expect(overflowRtl.sw, `RTL page overflow: ${JSON.stringify(overflowRtl)}`).toBeLessThanOrEqual(overflowRtl.iw + 1);
    // Same page in English: toolbar strip must stay contained as well.
    // (Language keys are per-account scoped like theme — update all of them.)
    await page.evaluate(() => {
      try {
        localStorage.setItem('dl.lang', 'en');
        const keys: string[] = [];
        for (let i = 0; i < localStorage.length; i++) {
          const k = localStorage.key(i);
          if (k && k.startsWith('dl.lang')) keys.push(k);
        }
        keys.forEach((k) => localStorage.setItem(k, 'en'));
      } catch { /* ignore */ }
    });
    await page.reload();
    await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
    await expect(page.locator('main')).toBeVisible({ timeout: 20000 });
    await expect(page.locator('canvas').first()).toBeVisible({ timeout: 20000 });
    await page.waitForTimeout(500);
    const overflowLtr = await page.evaluate(() => ({ sw: document.documentElement.scrollWidth, iw: window.innerWidth }));
    expect(overflowLtr.sw, `LTR page overflow: ${JSON.stringify(overflowLtr)}`).toBeLessThanOrEqual(overflowLtr.iw + 1);
  });
});
