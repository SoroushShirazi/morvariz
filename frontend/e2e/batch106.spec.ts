// Batch106 real E2E: dental scan role workflow on the isolated stack.
// Upload real synthetic STL (repo fixture, CC BY-SA 2.1 JP) → attach with role
// → Studio shows role groups → reassign via UI → persisted + screenshots.
// Synthetic data only, run-tagged, Test_E2E.
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { expect, test } from './error-telemetry';
import { loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');
const EVIDENCE = path.resolve(import.meta.dirname, '..', '..', 'docs', 'engineering', 'batch-106', 'evidence');

async function api<T>(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

test.describe('batch106 dental scan roles (isolated E2E)', () => {
  test('attach with role, studio groups, UI reassignment persists', async ({ page, request }) => {
    const tag = `b106-${Date.now()}`;
    const org = await seedOrg(request, tag);
    const login = await loginWithRetry(request, { userOrEmail: org.email, password: org.password, organizationId: org.orgId });
    const body = await login.json();
    const auth = { Authorization: `Bearer ${(body.tokens as { accessToken: string }).accessToken}` };

    const clinic = await api<{ clinicId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/clinics`, {
      name: `B106 CL ${tag}`.slice(0, 30), contactName: null, email: null, phone: null, address: null,
      preferences: null, contactConsent: true, preferredChannel: null,
    });
    const item = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/catalog/items`, {
      code: `B106${Date.now() % 100000}`, name: 'B106 Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null,
    });
    const created = await api<{ caseId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/cases`, {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `B106-${Date.now() % 100000}`, priority: 'Normal',
      dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    });
    await api(request, auth, 'POST', `/cases/${created.caseId}/submit`, {});

    const stl = await readFile(path.resolve(import.meta.dirname, '..', 'public', 'models', 'bodyParts3D-teeth.stl'));
    const up = await request.post(`${API}/orgs/${org.orgId}/files`, {
      headers: auth,
      multipart: { file: { name: 'arch-upper.stl', mimeType: 'model/stl', buffer: stl } },
    });
    expect(up.ok(), `upload STL → ${up.status()}`).toBeTruthy();
    const uploaded = (await up.json()) as { assetId: string };
    await api(request, auth, 'POST', `/cases/${created.caseId}/attachments`, { assetId: uploaded.assetId, role: 'upper-arch' });

    const list = await api<{ assetId: string; role: string | null }[]>(request, auth, 'GET', `/cases/${created.caseId}/attachments`, undefined);
    const row = list.find((a) => a.assetId === uploaded.assetId);
    expect(row?.role).toBe('upper-arch');

    const bad = await request.fetch(`${API}/cases/${created.caseId}/attachments/${uploaded.assetId}/role`, {
      method: 'POST', headers: { ...auth, 'Content-Type': 'application/json' }, data: JSON.stringify({ role: 'not-a-role' }),
    });
    expect(bad.status()).toBe(422);

    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    const { loginUI } = await import('./helpers');
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio?caseId=${created.caseId}`);
    await expect(page.getByText('Upper arch (1)').first()).toBeVisible({ timeout: 30000 });
    await page.screenshot({ path: `${EVIDENCE}/studio-role-groups-en.png` });
    await page.getByRole('button', { name: /Pick a case file/i }).click();
    const canvas = page.locator('canvas').first();
    await expect(canvas).toBeVisible({ timeout: 60000 });
    await page.screenshot({ path: `${EVIDENCE}/studio-model-loaded-en.png` });
    // Two role controls exist for the same link (scene card + attachments row);
    // both persist through the same endpoint, so either may drive the test.
    await page.getByLabel('Scan role: arch-upper.stl').first().selectOption('lower-arch');
    await expect(page.getByText('Lower arch (1)').first()).toBeVisible({ timeout: 15000 });
    await page.screenshot({ path: `${EVIDENCE}/studio-role-reassigned-en.png` });

    const after = await api<{ assetId: string; role: string | null }[]>(request, auth, 'GET', `/cases/${created.caseId}/attachments`, undefined);
    expect(after.find((a) => a.assetId === uploaded.assetId)?.role).toBe('lower-arch');
  });
});
