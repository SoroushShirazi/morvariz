// Case Preflight through the real UI + real API: a valid draft reads "Ready" with an honest
// missing-file warning, attaching a real STL clears it, and closing the case turns readiness into
// "Blocked" with a closed-case finding. No mock data anywhere.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

function binaryStl(): Buffer {
  const bytes = Buffer.alloc(134);
  bytes.writeUInt32LE(1, 80);
  let at = 84;
  for (const value of [0, 0, 1, -8, -8, 0, 8, -8, 0, 0, 8, 0]) {
    bytes.writeFloatLE(value, at);
    at += 4;
  }
  return bytes;
}


test('readiness reflects real case data and clears when a scan is attached', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `preflight-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Preflight Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `PF${String(Date.now()).slice(-6)}`, name: 'Preflight Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `PF-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 5 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;

  // The API verdict is the source of truth the UI renders.
  const apiReport = await (await request.get(`${API}/cases/${caseId}/preflight`, { headers: auth })).json();
  expect(apiReport.ready).toBe(true);
  expect(apiReport.findings.some((f: { code: string }) => f.code === 'case.no-assets')).toBe(true);

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);

  await expect(page.getByRole('heading', { name: 'Case readiness' })).toBeVisible();
  await expect(page.getByText('Ready', { exact: true })).toBeVisible();
  await expect(page.getByText('No file is attached to this case.')).toBeVisible();

  // Attach a real binary STL; the warning must disappear without a reload.
  // (Scoped to the Files section: the timeline note form also lists case files
  // in its attach dropdown since G10, so a page-wide exact-text match is ambiguous.)
  await page.setInputFiles('input[type="file"]', {
    name: 'arch.stl',
    mimeType: 'model/stl',
    buffer: binaryStl(),
  });
  const filesSection = page.locator('section', {
    has: page.getByRole('heading', { name: /Files|فایل/ }),
  });
  await expect(filesSection.getByText('arch.stl', { exact: true })).toBeVisible();
  await expect(page.getByText('No file is attached to this case.')).toHaveCount(0);

  // Closing the case is a blocker, and the UI says why.
  const cancelled = await request.post(`${API}/cases/${caseId}/cancel`, {
    headers: auth,
    data: { reason: 'client withdrew the case' },
  });
  expect(cancelled.status()).toBe(200);
  await page.reload();
  await expect(page.getByText('Blocked', { exact: true })).toBeVisible();
  await expect(page.getByText('The case is closed.')).toBeVisible();
});
