// G49 display prefs through the real UI (Test DB): font scale applies to the
// document root and persists per device; the display timezone persists and
// actually moves rendered timestamps; invalid stored values fall back safely.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg, reloadWithSession } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


test('display prefs persist and move rendered timestamps', async ({ page, request }) => {
  test.setTimeout(180_000);
  // Note: dl.tz is set explicitly per step, never via addInitScript — init
  // scripts re-run on every reload and would poison later assertions.
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'en');
  });
  const seed = await seedOrg(request, `display-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Display Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `DP${String(Date.now()).slice(-6)}`, name: 'Display Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const createdCase = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `DP-${Date.now()}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = createdCase.caseId as string;
  const noteBody = `tz probe ${Date.now()}`;
  expect((await request.post(`${API}/cases/${caseId}/notes`, {
    headers: auth, data: { body: noteBody, kind: 'Message' },
  })).status()).toBe(201);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);

  // Prefs live in topbar popovers on desktop (globe = language + timezone,
  // Aa = type scale) and in the same popovers as drawer sheets on mobile —
  // never as sidebar footer selects (removed in Phase 62). Escape-first keeps
  // popover/drawer state deterministic across steps.
  async function openPopover(trigger: RegExp) {
    await page.keyboard.press('Escape');
    const more = page.getByRole('button', { name: /More|بیشتر/ });
    if (await more.isVisible()) {
      await more.dispatchEvent('click');
      await page.getByRole('dialog').waitFor({ timeout: 15000 });
      await page.getByRole('dialog').getByRole('button', { name: trigger }).click();
    } else {
      await page.getByRole('button', { name: trigger }).click();
    }
    const panel = page.locator('[data-popover-panel]');
    await expect(panel).toBeVisible({ timeout: 10000 });
    return panel;
  }
  async function tzValue(): Promise<string> {
    const panel = await openPopover(/Language/);
    const value = await panel.getByLabel('Time zone').inputValue();
    await page.keyboard.press('Escape');
    return value;
  }
  async function setTimezone(value: string) {
    const panel = await openPopover(/Language/);
    await panel.getByLabel('Time zone').selectOption(value);
    await page.keyboard.press('Escape');
  }
  async function setFont(name: string) {
    const panel = await openPopover(/Font size/);
    await panel.getByRole('tablist', { name: 'Font size' }).getByRole('tab', { name, exact: true }).click();
    await page.keyboard.press('Escape');
  }

  // Invalid stored timezone falls back to System instead of crashing.
  await page.evaluate(() => localStorage.setItem('dl.tz', 'Mars/Olympus'));
  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  expect(await tzValue()).toBe('system');

  // Font scale applies to the document root and survives reload. Writes go to
  // the per-account scoped key while logged in (never the unscoped device key).
  await setFont('Large');
  await expect(page.locator('html[data-font="large"]')).toBeAttached({ timeout: 15000 });
  const fontKeys = await page.evaluate(() => Object.keys(localStorage).filter((k) => k.startsWith('dl.font:')));
  expect(fontKeys, 'one scoped font key (account A)').toHaveLength(1);
  expect(await page.evaluate((k) => localStorage.getItem(k!), fontKeys[0])).toBe('large');
  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  await expect(page.locator('html[data-font="large"]')).toBeAttached({ timeout: 15000 });
  await setFont('Standard');
  await expect(page.locator('html[data-font]')).toHaveCount(0);

  // The timezone pref moves a real rendered timestamp (Tehran vs New York
  // always differ, whatever the device zone is).
  const noteLi = page.locator('li').filter({ hasText: noteBody });
  await expect(noteLi).toBeVisible({ timeout: 15000 });
  await setTimezone('Asia/Tehran');
  const tehran = await noteLi.innerText();
  await setTimezone('America/New_York');
  const york = await noteLi.innerText();
  expect(york).not.toEqual(tehran);
  const tzKeys = await page.evaluate(() => Object.keys(localStorage).filter((k) => k.startsWith('dl.tz:')));
  expect(tzKeys, 'one scoped tz key').toHaveLength(1);
  expect(await page.evaluate((k) => localStorage.getItem(k!), tzKeys[0])).toBe('America/New_York');
  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  expect(await tzValue()).toBe('America/New_York');
  expect(errors, 'console pageerrors').toEqual([]);
});
