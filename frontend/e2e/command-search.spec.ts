// Command-palette quick search (real records, Test DB): the palette searches
// cases, clinics, and catalog items through the same permission-guarded list
// endpoints the pages use (q + pageSize=5, debounced). Groups with no access
// stay hidden and navigation never breaks; short queries stay nav-only.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


async function openPalette(page: import('@playwright/test').Page, orgId: string) {
  await page.goto(`/org/${orgId}/members`);
  // Two palette triggers share a name on desktop (top bar + sidebar); the
  // top-bar trigger carries the Ctrl+K hint, so it is unambiguous.
  await page.getByRole('button', { name: /Ctrl\+K/ }).click();
  await expect(page.getByPlaceholder(/Search modules and records/)).toBeVisible();
}

async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}

test('palette finds a clinic by name and navigates to its detail', async ({ page, request }) => {
  test.skip((page.viewportSize()?.width ?? 1280) < 768, 'desktop viewport only');
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `pal-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const stamp = String(Date.now()).slice(-6);
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Palette Clinic ${stamp}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };

  await loginUI(page, seed.email, seed.password);
  await openPalette(page, seed.orgId);
  await page.getByPlaceholder(/Search modules and records/).fill(`Palette Clinic ${stamp}`);
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByText(`Palette Clinic ${stamp}`)).toBeVisible({ timeout: 15000 });
  await dialog.getByText(`Palette Clinic ${stamp}`).click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/clinics/${clinic.clinicId}`));
});

test('palette arrow keys walk results and Enter opens the focused record', async ({ page, request }) => {
  test.skip((page.viewportSize()?.width ?? 1280) < 768, 'desktop viewport only');
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `palkeys-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const stamp = String(Date.now()).slice(-6);
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Key Clinic ${stamp}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };

  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, seed.email, seed.password);
  await openPalette(page, seed.orgId);
  const box = page.getByPlaceholder(/Search modules and records/);
  await box.fill(`Key Clinic ${stamp}`);
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByText(`Key Clinic ${stamp}`)).toBeVisible({ timeout: 15000 });
  // Arrow down from the input focuses the first result; Enter opens it.
  await box.press('ArrowDown');
  await expect(dialog.getByRole('button', { name: new RegExp(`Key Clinic ${stamp}`) })).toBeFocused({ timeout: 15000 });
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/clinics/${clinic.clinicId}`));
  expect(errors, 'console pageerrors').toEqual([]);
});

test('palette finds a case by patient ref and a catalog item by code', async ({ page, request }) => {
  test.skip((page.viewportSize()?.width ?? 1280) < 768, 'desktop viewport only');
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `pal-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const stamp = String(Date.now()).slice(-6);
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Pal Clinic ${stamp}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `PL${stamp}`, name: `Palette Crown ${stamp}`, category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `PAL-${stamp}`, priority: 'Normal',
        dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };

  await loginUI(page, seed.email, seed.password);
  await openPalette(page, seed.orgId);
  const box = page.getByPlaceholder(/Search modules and records/);
  await box.fill(`PAL-${stamp}`);
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByText(`PAL-${stamp}`)).toBeVisible({ timeout: 15000 });
  await dialog.getByText(`PAL-${stamp}`).click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases/${created.caseId}`));

  await openPalette(page, seed.orgId);
  await page.getByPlaceholder(/Search modules and records/).fill(`PL${stamp}`);
  await expect(page.getByRole('dialog').getByText(`Palette Crown ${stamp}`)).toBeVisible({ timeout: 15000 });
});

test('palette stays nav-only for short queries and honest on no match', async ({ page, request }) => {
  test.skip((page.viewportSize()?.width ?? 1280) < 768, 'desktop viewport only');
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `pal-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await openPalette(page, seed.orgId);
  const box = page.getByPlaceholder(/Search modules and records/);
  const dialog = page.getByRole('dialog');
  await box.fill('c');
  await expect(dialog.getByText('Cases')).toBeVisible();
  // Short queries stay nav-only for records (search needs 2+ chars), but the
  // permission-gated quick commands are local and may legitimately match.
  await expect(dialog.locator('section')).toHaveCount(1);
  await expect(dialog.getByText('Commands', { exact: true })).toBeVisible();
  await box.fill(`zzz-no-such-record-${Date.now()}`);
  await expect(dialog.getByText('No results.')).toBeVisible({ timeout: 15000 });
});

test('palette debounces rapid typing into a single batched search', async ({ page, request }) => {
  test.skip((page.viewportSize()?.width ?? 1280) < 768, 'desktop viewport only');
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `pal-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await openPalette(page, seed.orgId);
  const seen: string[] = [];
  page.on('request', (req) => {
    const url = req.url();
    if (url.includes('/api/v1/orgs/') && url.includes('?q=')) seen.push(url);
  });
  // Six keystrokes inside one debounce window must not fan out per keystroke.
  await page.getByPlaceholder(/Search modules and records/).pressSequentially('PalDeb', { delay: 30 });
  await expect
    .poll(async () => seen.filter((u) => u.includes('/cases?')).length, { timeout: 15000 })
    .toBeLessThanOrEqual(2);
  await page.waitForTimeout(600);
  const counts = {
    cases: seen.filter((u) => u.includes('/cases?')).length,
    clinics: seen.filter((u) => u.includes('/clinics?')).length,
    items: seen.filter((u) => u.includes('/catalog/items?')).length,
  };
  expect(counts.cases).toBeLessThanOrEqual(2);
  expect(counts.clinics).toBeLessThanOrEqual(2);
  expect(counts.items).toBeLessThanOrEqual(2);
  expect(counts.cases + counts.clinics + counts.items).toBeGreaterThan(0);
});

test('palette opens from the mobile drawer and finds a clinic', async ({ page, request }) => {
  test.skip((page.viewportSize()?.width ?? 1280) >= 768, 'mobile viewport only');
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `palm-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const stamp = String(Date.now()).slice(-6);
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Palm Clinic ${stamp}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/members`);
  await page.getByRole('button', { name: /More/ }).click();
  const drawer = page.getByRole('dialog');
  await expect(drawer).toBeVisible();
  await drawer.getByRole('button', { name: /Search modules and records/ }).click();
  await expect(page.getByPlaceholder(/Search modules and records/)).toBeVisible();
  await page.getByPlaceholder(/Search modules and records/).fill(`Palm Clinic ${stamp}`);
  const palette = page.getByRole('dialog');
  await expect(palette.getByText(`Palm Clinic ${stamp}`)).toBeVisible({ timeout: 15000 });
  await palette.getByText(`Palm Clinic ${stamp}`).click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/clinics/${clinic.clinicId}`));
});
