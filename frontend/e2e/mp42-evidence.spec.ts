// Feature 42 evidence: advanced commercial intelligence against the actual
// backend (Test DB only). No mocks: seed real rules/contracts/discounts/
// negotiations/price changes via API, verify the workspace, evaluation
// breakdown, RTL, mobile and cross-org isolation with genuine screenshots.

import { mkdirSync } from 'node:fs';
import path from 'node:path';
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/features/feature-42-advanced-commercial-intelligence/evidence';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(350);
  await page.screenshot({ path: `${EVIDENCE}/${file}`, fullPage: false });
}

async function authFor(request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  const body = (await login.json()) as { tokens: { accessToken: string } };
  return { Authorization: `Bearer ${body.tokens.accessToken}` };
}

function iso(daysFromNow: number): string {
  const d = new Date(Date.now() + daysFromNow * 86_400_000);
  return d.toISOString().slice(0, 10);
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop.');
test.setTimeout(240_000);

test('mp42 evidence: commercial workspace, evaluation, RTL, mobile and isolation', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp42-${Date.now()}`);
  const auth = await authFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const orgUrl = `/org/${seed.orgId}`;

  // ── Seed: clinic, catalog item, price list ───────────────────────────────
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Com Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json() as { clinicId: string };
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `COM42-${tag}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 120, currency: 'USD', description: null },
  })).json() as { itemId: string };
  const list = await (await request.post(`${API}/orgs/${seed.orgId}/price-lists`, {
    headers: auth,
    data: { name: `Standard ${tag}`, currency: 'USD', validFrom: iso(-1), validTo: iso(365) },
  })).json() as { listId: string };
  await request.post(`${API}/price-lists/${list.listId}/prices`, {
    headers: auth, data: { itemId: item.itemId, unitPrice: 150 },
  });

  // ── Seed: pricing rule, contract, discount, negotiation, price change ────
  await request.post(`${API}/orgs/${seed.orgId}/commercial/rules`, {
    headers: auth,
    data: { name: `Priority fee ${tag}`, type: 'Percentage', value: 5, scope: 'All',
      targetJson: '[]', clinicScopeJson: '[]', priority: 10, validFrom: iso(-1), validTo: iso(365) },
  });
  const contract = await (await request.post(`${API}/orgs/${seed.orgId}/commercial/contracts`, {
    headers: auth,
    data: { clinicId: clinic.clinicId, number: `CT-42-${tag}`, title: 'Annual Crown Supply',
      currency: 'USD', startDate: iso(-1), endDate: iso(365), priceListId: null },
  })).json() as { id: string };
  await request.post(`${API}/commercial/contracts/${contract.id}/lines`, {
    headers: auth, data: { itemId: item.itemId, unitPrice: 130, discountPercent: null },
  });
  expect((await request.post(`${API}/commercial/contracts/${contract.id}/status`, {
    headers: auth, data: { status: 'Active' },
  })).status()).toBe(200);

  await request.post(`${API}/orgs/${seed.orgId}/commercial/discounts`, {
    headers: auth,
    data: { name: `Volume ${tag}`, type: 'Percentage', value: 10, minAmount: 0, minQuantity: 2,
      itemScopeJson: '[]', categoryScopeJson: '[]', clinicScopeJson: '[]', stacking: 'All',
      validFrom: iso(-1), validTo: iso(365) },
  });
  const negotiation = await (await request.post(`${API}/orgs/${seed.orgId}/commercial/negotiations`, {
    headers: auth,
    data: { clinicId: clinic.clinicId, itemId: item.itemId, unitPrice: 95, currency: 'USD',
      validFrom: iso(-1), validTo: iso(180), contractId: null, reason: 'Volume agreement' },
  })).json() as { id: string };
  const submit = await (await request.post(`${API}/commercial/negotiations/${negotiation.id}/submit`, { headers: auth })).json() as { status: string };
  expect(submit.status).toBe('Approved'); // auto-approved below threshold (no policy)

  const change = await (await request.post(`${API}/orgs/${seed.orgId}/commercial/price-changes`, {
    headers: auth,
    data: { listId: list.listId, effectiveDate: iso(0), reason: 'Material cost increase',
      lines: [{ itemId: item.itemId, newPrice: 160 }] },
  })).json() as { id: string };
  await request.post(`${API}/commercial/price-changes/${change.id}/submit`, { headers: auth });
  expect((await request.post(`${API}/commercial/price-changes/${change.id}/apply`, { headers: auth })).status()).toBe(200);

  // ── Evaluation through the single authoritative engine ───────────────────
  const quote = await (await request.post(`${API}/orgs/${seed.orgId}/commercial/evaluate`, {
    headers: auth,
    data: { itemId: item.itemId, clinicId: clinic.clinicId, quantity: 4, on: null },
  })).json() as { unitPrice: number; lineTotal: number; source: string; breakdown: { kind: string; excluded?: boolean }[] };
  expect(quote.source).toBe('negotiated-price');  // precedence 1: negotiated beats contract/list
  expect(quote.unitPrice).toBe(99.75);            // 95 + 5% rule
  expect(quote.lineTotal).toBe(359.1);            // 99.75×4 − 10% discount
  expect(quote.breakdown.some((s) => s.kind === 'base' && !s.excluded)).toBe(true);
  expect(quote.breakdown.some((s) => s.kind === 'rule')).toBe(true);
  expect(quote.breakdown.some((s) => s.kind === 'discount')).toBe(true);

  // ── Cross-org isolation: another org must never see this contract ───────
  const seed2 = await seedOrg(request, `mp42b-${Date.now()}`);
  const auth2 = await authFor(request, seed2.email, seed2.password, seed2.orgId);
  expect((await request.get(`${API}/commercial/contracts/${contract.id}`, { headers: auth2 })).status()).toBe(404);
  expect((await request.post(`${API}/orgs/${seed2.orgId}/commercial/evaluate`, {
    headers: auth2, data: { itemId: item.itemId, clinicId: clinic.clinicId, quantity: 1, on: null },
  })).status()).toBe(404);

  // ── UI: English workspace ────────────────────────────────────────────────
  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, seed.email, seed.password);
  await page.goto(`${orgUrl}/commercial`);
  await expect(page.getByRole('heading', { name: 'Advanced Commercial Intelligence' })).toBeVisible({ timeout: 20_000 });
  await expect(page.getByRole('tab', { name: 'Pricing rules' })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'commercial-overview-en.png');

  await page.getByRole('tab', { name: 'Pricing rules' }).click();
  await expect(page.getByText(`Priority fee ${tag}`)).toBeVisible({ timeout: 20_000 });
  await shot(page, 'commercial-rules-en.png');

  await page.getByRole('tab', { name: 'Contracts' }).click();
  await expect(page.getByText(`CT-42-${tag}`).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'commercial-contracts-en.png');

  await page.getByRole('tab', { name: 'Negotiated pricing' }).click();
  await expect(page.getByText('Volume agreement')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'commercial-negotiations-en.png');

  await page.getByRole('tab', { name: 'Price changes' }).click();
  await expect(page.getByText('Material cost increase')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'commercial-changes-en.png');

  await page.getByRole('tab', { name: 'Evaluate & simulate' }).click();
  await page.getByRole('combobox', { name: 'Service' }).selectOption(item.itemId);
  await page.getByRole('combobox', { name: 'Clinic' }).selectOption(clinic.clinicId);
  await page.getByLabel('Quantity').fill('4');
  await page.getByRole('button', { name: 'Evaluate price' }).click();
  await expect(page.getByText('Calculation steps')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(/Negotiated price/)).toBeVisible({ timeout: 20_000 });
  await shot(page, 'commercial-evaluate-en.png');

  // ── Persian RTL ──────────────────────────────────────────────────────────
  await page.evaluate(() => localStorage.setItem('dl.lang', 'fa'));
  await page.reload();
  await expect(page.getByRole('heading', { name: 'هوش تجاری پیشرفته' })).toBeVisible({ timeout: 20_000 });
  await page.getByRole('tab', { name: 'محاسبه و شبیه‌سازی' }).click();
  await page.getByRole('combobox', { name: 'خدمت' }).selectOption(item.itemId);
  await page.getByRole('combobox', { name: 'کلینیک' }).selectOption(clinic.clinicId);
  await page.getByLabel('تعداد').fill('4');
  await page.getByRole('button', { name: 'محاسبه قیمت' }).click();
  await expect(page.getByText('گام‌های محاسبه')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'commercial-evaluate-fa.png');

  // ── Mobile viewport (same run, genuine capture) ──────────────────────────
  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForTimeout(400);
  await shot(page, 'commercial-mobile-fa.png');
});
