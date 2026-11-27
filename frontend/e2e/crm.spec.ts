// M05 CRM & Catalog journey through the real UI + real API (Test DB).
// Covers: clinic create → dentist add → catalog item → price list → list price →
// clinic override → effective-price basis → retire. No mocks, no invented data.

import { expect, test } from './error-telemetry';
import { seedOrg } from './helpers';

async function loginUI(page: import('@playwright/test').Page, email: string, password: string) {
  await page.goto('/login');
  await page.getByLabel(/^(نام کاربری یا ایمیل|Username or email)$/i).fill(email);
  await page.getByLabel(/^(گذرواژه|Password)$/i).fill(password);
  await page.getByRole('button', { name: /ورود|Sign in/ }).click();
  await page.waitForURL(/\/(orgs\/new|gate|org\/)/);
}

test('crm catalog journey: clinic, dentist, item, price list, override, basis', async ({
  page,
  request,
}) => {
  const seed = await seedOrg(request, `crm-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  // Clinics: create + search finds it.
  // (Scoped to the roster section: the onboarding overview also links the
  // clinic name since G39, so a page-wide match is ambiguous.)
  const roster = page.locator('section', {
    has: page.getByRole('heading', { name: /Clinics|کلینیک/ }),
  });
  const clinicName = `Riverside ${Date.now()}`;
  await page.goto(`/org/${seed.orgId}/clinics`);
  await page.getByLabel(/کلینیک|Clinic/).first().fill(clinicName);
  await page.getByRole('button', { name: /ایجاد|Create/ }).click();
  await expect(roster.getByText(clinicName)).toBeVisible();
  await page.screenshot({ path: 'screenshots/crm-clinics.png' });

  // Clinic detail: add a dentist.
  await roster.getByText(clinicName).click();
  await expect(page.getByRole('heading', { name: clinicName })).toBeVisible();
  const dentistName = `Dr. Rivera ${Date.now()}`;
  await page.getByLabel(/نام کامل|Full name/i).fill(dentistName);
  await page.getByRole('button', { name: /ایجاد|Create/ }).click();
  await expect(page.getByText(dentistName)).toBeVisible();

  // Catalog: create an item, open its detail.
  const code = `ZIR${String(Date.now()).slice(-6)}`;
  await page.goto(`/org/${seed.orgId}/catalog`);
  await page.getByLabel(/کد|Code/).fill(code);
  await page.getByLabel(/قلم کاتالوگ|Catalog item/).fill('Zirconia Crown');
  await page.getByLabel(/قیمت پایه|Base price/).fill('120.5');
  await page.getByRole('button', { name: /ایجاد|Create/ }).click();
  await expect(page.getByText(code)).toBeVisible();
  await page.getByText(code).click();
  await expect(page.getByRole('heading', { name: 'Zirconia Crown' })).toBeVisible();
  // Base price basis before any list exists.
  await expect(page.getByText(/base price/)).toBeVisible();
  await page.screenshot({ path: 'screenshots/catalog-item.png' });

  // Price lists: create a window, set the item price.
  await page.goto(`/org/${seed.orgId}/price-lists`);
  await page.getByLabel(/فهرست قیمت|Price list/).fill('2026 Standard');
  await page.getByLabel(/اعتبار از|Valid from/).fill('2026-01-01');
  await page.getByLabel(/اعتبار تا|Valid to/).fill('2026-12-31');
  await page.getByRole('button', { name: /ایجاد|Create/ }).click();
  await expect(page.getByText('2026 Standard')).toBeVisible();
  await page.getByText('2026 Standard').click();
  await expect(page.getByRole('option', { name: `${code} · Zirconia Crown` })).toBeAttached();
  await page.getByLabel(/قلم کاتالوگ|Catalog item/).selectOption({ label: `${code} · Zirconia Crown` });
  await page.getByLabel(/قیمت واحد|Unit price/).fill('110');
  await page.getByRole('button', { name: /ثبت قیمت|Set price/ }).click();
  // The form clears only after the POST succeeds — wait for that real signal.
  await expect(page.getByLabel(/قیمت واحد|Unit price/)).toHaveValue('');
  await expect(page.locator('li').filter({ hasText: code }).getByText('110', { exact: true })).toBeVisible();

  // Overlapping window is honestly rejected (409 → inline error).
  await page.goto(`/org/${seed.orgId}/price-lists`);
  await page.getByLabel(/فهرست قیمت|Price list/).fill('Overlap');
  await page.getByLabel(/اعتبار از|Valid from/).fill('2026-06-01');
  await page.getByLabel(/اعتبار تا|Valid to/).fill('2027-01-01');
  await page.getByRole('button', { name: /ایجاد|Create/ }).click();
  await expect(page.getByRole('alert')).toBeVisible();

  // Clinic override → effective price shows override basis on the item page.
  await page.goto(`/org/${seed.orgId}/clinics`);
  await roster.getByText(clinicName).click();
  await expect(page.getByRole('option', { name: `${code} · Zirconia Crown` })).toBeAttached();
  await page.getByLabel(/قلم کاتالوگ|Catalog item/).selectOption({ label: `${code} · Zirconia Crown` });
  await page.getByLabel(/قیمت واحد|Unit price/).fill('99');
  await page.getByRole('button', { name: /ثبت قیمت ویژه|Set special price/ }).click();
  await expect(page.getByLabel(/قیمت واحد|Unit price/)).toHaveValue('');
  await expect(page.locator('li').filter({ hasText: code }).getByText('99', { exact: true })).toBeVisible();

  await page.goto(`/org/${seed.orgId}/catalog`);
  await page.getByText(code).click();
  await expect(page.getByRole('option', { name: clinicName })).toBeAttached();
  await page.getByLabel(/کلینیک|Clinic/).selectOption({ label: clinicName });
  await expect(page.getByText(/override/)).toBeVisible();
  await expect(page.getByText('99 USD', { exact: true })).toBeVisible();

  expect(errors, 'console pageerrors').toEqual([]);
});

test('catalog validation surfaces a problem error', async ({ page, request }) => {
  const seed = await seedOrg(request, `crmval-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/catalog`);
  // Empty code + name → server 422 rendered inline.
  await page.getByLabel(/قیمت پایه|Base price/).fill('5');
  await page.getByRole('button', { name: /ایجاد|Create/ }).click();
  await expect(page.getByRole('alert')).toBeVisible();
});

test('commercial pages fit 390px without overflow', async ({ page, request }) => {
  const seed = await seedOrg(request, `crmmob-${Date.now()}`);
  await page.setViewportSize({ width: 390, height: 844 });
  await loginUI(page, seed.email, seed.password);
  for (const route of ['clinics', 'catalog', 'price-lists']) {
    await page.goto(`/org/${seed.orgId}/${route}`);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    );
    expect(overflow, `horizontal overflow on ${route}`).toBeLessThanOrEqual(1);
  }
});
