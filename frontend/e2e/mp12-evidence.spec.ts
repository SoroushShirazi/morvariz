// MP12 evidence capture: real app + Test stack, seeded org/case with permanent +
// deciduous lines, a prosthesis group, and a case-level scan asset. Saves PNGs to
// docs/product/dental-anatomy/evidence/. Never patient data: synthetic Zirconia Crown.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const EVIDENCE = '../docs/product/dental-anatomy/evidence';

async function seedChartCase(request: import('@playwright/test').APIRequestContext, tag: string) {
  const seed = await seedOrg(request, tag);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Anatomy Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `AN${String(Date.now()).slice(-6)}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 120, currency: 'USD', description: null },
  })).json();
  const groupId = crypto.randomUUID();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `AN-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [
        { catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, notes: 'Margin verified on die.' },
        { catalogItemId: item.itemId, tooth: '36', shade: 'A3', material: null, quantity: 1, notes: null },
        { catalogItemId: item.itemId, tooth: '51', shade: 'A1', material: null, quantity: 1, notes: null },
        { catalogItemId: item.itemId, tooth: '14', shade: 'A2', material: null, quantity: 1, notes: null, prosthesisGroupId: groupId, unitRole: 'abutment' },
        { catalogItemId: item.itemId, tooth: '15', shade: 'A2', material: null, quantity: 1, notes: null, prosthesisGroupId: groupId, unitRole: 'pontic' },
      ],
    },
  })).json();
  const caseId = created.caseId as string;
  // Case-level scan asset with Upper-arch role (never attributed to a tooth).
  const stl = Buffer.from('solid upper\nfacet normal 0 0 1\nouter loop\nvertex 0 0 0\nvertex 1 0 0\nvertex 0 1 0\nendloop\nendfacet\nendsolid upper\n', 'utf8');
  const uploadRes = await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'upper.stl', mimeType: 'model/stl', buffer: stl } },
  });
  const uploaded = await uploadRes.json();
  await request.post(`${API}/cases/${caseId}/attachments/${uploaded.assetId}/role`, {
    headers: auth,
    data: { role: 'upper-arch' },
  });
  return { seed, caseId };
}

async function loginWithPrefs(page: import('@playwright/test').Page, email: string, password: string, lang: string, theme: string) {
  await page.addInitScript(
    ({ lang, theme }) => {
      localStorage.setItem('dl.lang', lang);
      localStorage.setItem('dl.theme', theme);
    },
    { lang, theme },
  );
  await loginUI(page, email, password);
}

test('mp12 evidence: desktop EN chart, details, notations, table, deciduous', async ({ page, request }) => {
  const { seed, caseId } = await seedChartCase(request, `mp12ev-${Date.now()}`);
  await loginWithPrefs(page, seed.email, seed.password, 'en', 'light');
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const chartSection = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Dental chart' }) });
  await expect(chartSection.getByText('5 teeth with items')).toBeVisible({ timeout: 15000 });
  await page.screenshot({ path: `${EVIDENCE}/chart-desktop-en.png`, fullPage: true });

  await chartSection.getByRole('button', { name: /FDI 11/ }).click();
  await expect(chartSection.getByText('Zirconia Crown').first()).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/chart-selected-desktop-en.png`, fullPage: true });

  await chartSection.getByRole('tab', { name: 'Universal' }).click();
  await expect(chartSection.getByRole('button', { name: /Universal 8/ })).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/chart-universal-desktop-en.png`, fullPage: true });
  await chartSection.getByRole('tab', { name: 'Palmer' }).click();
  await expect(chartSection.getByRole('button', { name: /Palmer 1┘/ })).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/chart-palmer-desktop-en.png`, fullPage: true });
  await chartSection.getByRole('tab', { name: 'FDI' }).click();

  await chartSection.getByRole('tab', { name: 'Table' }).click();
  await expect(chartSection.getByRole('table')).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/chart-table-desktop-en.png`, fullPage: true });
  await chartSection.getByRole('tab', { name: 'Chart' }).click();

  await chartSection.getByRole('tab', { name: 'Deciduous teeth' }).click();
  await expect(chartSection.getByRole('button', { name: /FDI 51/ })).toBeVisible();
  await chartSection.getByRole('button', { name: /FDI 51/ }).click();
  await expect(chartSection.getByText('Zirconia Crown').first()).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/chart-deciduous-desktop-en.png`, fullPage: true });

  // Grouped bridge units 14+15 share one prosthesis group.
  await chartSection.getByRole('tab', { name: 'Permanent teeth' }).click();
  await chartSection.getByRole('button', { name: /FDI 14/ }).click();
  await expect(chartSection.getByText('Prosthesis group').first()).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/chart-group-desktop-en.png`, fullPage: true });

  // Full chart page with case files (scan role) and Workbench link.
  await page.goto(`/org/${seed.orgId}/cases/${caseId}/chart`);
  await expect(page.getByText('5 teeth with items')).toBeVisible({ timeout: 15000 });
  await page.getByRole('heading', { name: 'Dental chart' }).first().scrollIntoViewIfNeeded();
  await page.waitForTimeout(500);
  await page.screenshot({ path: `${EVIDENCE}/chart-full-desktop-en.png` });
});

test('mp12 evidence: FA RTL desktop', async ({ page, request }) => {
  const { seed, caseId } = await seedChartCase(request, `mp12fa-${Date.now()}`);
  await loginWithPrefs(page, seed.email, seed.password, 'fa', 'light');
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  await expect(page.getByRole('heading', { name: 'نمودار دندانی' })).toBeVisible({ timeout: 15000 });
  await page.screenshot({ path: `${EVIDENCE}/chart-desktop-fa.png`, fullPage: true });
});

test('mp12 evidence: AR RTL tablet', async ({ page, request }) => {
  const { seed, caseId } = await seedChartCase(request, `mp12ar-${Date.now()}`);
  await page.setViewportSize({ width: 1180, height: 820 });
  await loginWithPrefs(page, seed.email, seed.password, 'ar', 'light');
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  await expect(page.getByRole('heading', { name: 'مخطط الأسنان' })).toBeVisible({ timeout: 15000 });
  await page.screenshot({ path: `${EVIDENCE}/chart-tablet-ar.png`, fullPage: true });
});

test('mp12 evidence: DE LTR desktop', async ({ page, request }) => {
  const { seed, caseId } = await seedChartCase(request, `mp12de-${Date.now()}`);
  await loginWithPrefs(page, seed.email, seed.password, 'de', 'light');
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  await expect(page.getByRole('heading', { name: 'Zahnschema' })).toBeVisible({ timeout: 15000 });
  await page.screenshot({ path: `${EVIDENCE}/chart-desktop-de.png`, fullPage: true });
});

test('mp12 evidence: EN dark mobile', async ({ page, request }) => {
  const { seed, caseId } = await seedChartCase(request, `mp12mob-${Date.now()}`);
  await page.setViewportSize({ width: 390, height: 844 });
  await loginWithPrefs(page, seed.email, seed.password, 'en', 'dark');
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  await expect(page.getByRole('heading', { name: 'Dental chart' })).toBeVisible({ timeout: 15000 });
  const chartSection = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Dental chart' }) });
  await chartSection.getByRole('button', { name: /FDI 11/ }).scrollIntoViewIfNeeded();
  await chartSection.getByRole('button', { name: /FDI 11/ }).click();
  await expect(chartSection.getByText('Zirconia Crown').first()).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/chart-mobile-dark-en.png`, fullPage: true });
});
