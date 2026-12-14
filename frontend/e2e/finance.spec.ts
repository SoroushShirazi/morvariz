// Journey E — finance end to end through the real UI + real API (Test DB):
// accepted case → invoice (snapshot totals) → issue → partial/full payments with live
// balance → paid persistence across reload; ineligible-case and overpayment errors are
// localized; cross-org access is blind; no mock figures anywhere.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  const body = (await login.json()) as { tokens: { accessToken: string } };
  return body.tokens.accessToken;
}

async function acceptedCase(
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>,
  orgId: string,
  suffix: string,
  price = 120,
): Promise<{ caseId: string; clinicId: string; itemId: string }> {
  const clinic = (await (
    await request.post(`${API}/orgs/${orgId}/clinics`, {
      headers: auth,
      data: {
        name: `Fin Clinic ${suffix}`,
        contactName: null,
        email: null,
        phone: null,
        address: null,
        preferences: null,
        contactConsent: true,
        preferredChannel: null,
      },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${orgId}/catalog/items`, {
      headers: auth,
      data: {
        code: `FN${suffix}`,
        name: 'Finance Crown',
        category: 'Crown',
        unit: 'unit',
        basePrice: price,
        currency: 'USD',
        description: null,
      },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId,
        dentistId: null,
        patientRef: `FIN-${suffix}`,
        priority: 'Normal',
        dueDate: new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10),
        notes: null,
        lines: [
          { catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 2, notes: null },
        ],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  return { caseId: created.caseId, clinicId: clinic.clinicId, itemId: item.itemId };
}

test('Journey E: invoice from snapshots, issue, partial + full payment, persistence', async ({
  page,
  request,
}) => {
  const seed = await seedOrg(request, `fine2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId } = await acceptedCase(request, auth, seed.orgId, `e${Date.now() % 100000}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const finance = page.locator('section', {
    has: page.getByRole('heading', { name: /صورتحساب‌ها|Invoices|الفواتير|Rechnungen/ }),
  });
  await expect(finance.getByText(/هنوز صورتحسابی ثبت نشده|No invoices yet|لا توجد فواتير|Noch keine Rechnungen/)).toBeVisible({
    timeout: 15000,
  });

  // Create with a discount: 2 × 120 − 10 = 230.
  await finance.getByLabel(/تخفیف|Discount|الخصم|Rabatt/).fill('10');
  await finance.getByRole('button', { name: /صورتحساب جدید|New invoice|فاتورة جديدة|Neue Rechnung/ }).click();
  await expect(finance.getByText(/^(Draft|پیش‌نویس)$/)).toBeVisible({ timeout: 15000 });
  await expect(
    finance.getByText(/جمع کل: 230 USD|Total: 230 USD|الإجمالي: 230 USD|Gesamt: 230 USD/),
  ).toBeVisible();

  // Issue → record a partial payment of 100 → PartiallyPaid with 130 balance.
  await finance.getByRole('button', { name: /صدور صورتحساب|Issue invoice|إصدار الفاتورة|Rechnung freigeben/ }).click();
  const issueDialog = page.getByRole('dialog');
  await expect(issueDialog).toBeVisible({ timeout: 15000 });
  await issueDialog.getByRole('button', { name: /صدور صورتحساب|Issue invoice|إصدار الفاتورة|Rechnung freigeben/ }).click();
  await expect(finance.getByText(/^(Issued|صادرشده)$/)).toBeVisible({ timeout: 15000 });
  await finance.getByRole('button', { name: /ثبت پرداخت|Record payment|تسجيل دفعة|Zahlung erfassen/ }).first().click();
  await finance.getByLabel(/مبلغ پرداخت|Payment amount|مبلغ الدفعة|Zahlungsbetrag/).fill('100');
  await finance.getByLabel(/روش پرداخت|Payment method|طريقة الدفع|Zahlungsmethode/).fill('transfer');
  await finance.getByLabel(/شماره پیگیری|Reference|المرجع|Referenz/).fill('E2E-1');
  await finance.getByRole('button', { name: /ثبت پرداخت|Record payment|تسجيل دفعة|Zahlung erfassen/ }).last().click();
  await expect(finance.getByText(/^(Partially paid|نیمه‌پرداخت)$/)).toBeVisible({ timeout: 15000 });
  await expect(
    finance.getByText(/مانده قابل پرداخت: 130 USD|Balance due: 130 USD|الرصيد المستحق: 130 USD|Offener Betrag: 130 USD/),
  ).toBeVisible();

  // Overpayment is honestly rejected (localized validation, no state change).
  await finance.getByRole('button', { name: /ثبت پرداخت|Record payment|تسجيل دفعة|Zahlung erfassen/ }).first().click();
  await finance.getByLabel(/مبلغ پرداخت|Payment amount|مبلغ الدفعة|Zahlungsbetrag/).fill('200');
  await finance.getByRole('button', { name: /ثبت پرداخت|Record payment|تسجيل دفعة|Zahlung erfassen/ }).last().click();
  await expect(finance.getByRole('alert')).toBeVisible({ timeout: 15000 });
  await finance.getByRole('button', { name: /انصراف|Cancel|إلغاء|Abbrechen/ }).first().click();

  // Pay the rest → Paid, and it survives a full reload.
  await finance.getByRole('button', { name: /ثبت پرداخت|Record payment|تسجيل دفعة|Zahlung erfassen/ }).first().click();
  await finance.getByLabel(/مبلغ پرداخت|Payment amount|مبلغ الدفعة|Zahlungsbetrag/).fill('130');
  await finance.getByRole('button', { name: /ثبت پرداخت|Record payment|تسجيل دفعة|Zahlung erfassen/ }).last().click();
  await expect(finance.getByText(/^(Paid|پرداخت‌شده)$/)).toBeVisible({ timeout: 15000 });
  await expect(
    finance.getByText(/مانده قابل پرداخت: 0 USD|Balance due: 0 USD|الرصيد المستحق: 0 USD|Offener Betrag: 0 USD/),
  ).toBeVisible();
  await page.reload();
  const financeAfter = page.locator('section', {
    has: page.getByRole('heading', { name: /صورتحساب‌ها|Invoices|الفواتير|Rechnungen/ }),
  });
  await expect(financeAfter.getByText(/^(Paid|پرداخت‌شده)$/)).toBeVisible({ timeout: 15000 });
  await expect(
    financeAfter.getByText(/جمع کل: 230 USD|Total: 230 USD|الإجمالي: 230 USD|Gesamt: 230 USD/),
  ).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('Journey E: clinic statement aggregates receivables with CSV export', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `finstmt-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId, clinicId } = await acceptedCase(request, auth, seed.orgId, `s${Date.now() % 100000}`);
  // 2 × 120 = 240, issued, 100 paid → 140 outstanding (all through the real API).
  const invoice = (await (
    await request.post(`${API}/orgs/${seed.orgId}/invoices`, {
      headers: auth, data: { caseId, dueDate: null, discountAmount: 0 },
    })
  ).json()) as { invoiceId: string; invoiceNumber: string };
  expect(await (await request.post(`${API}/invoices/${invoice.invoiceId}/issue`, { headers: auth })).status()).toBe(200);
  expect(
    await (
      await request.post(`${API}/invoices/${invoice.invoiceId}/payments`, {
        headers: auth,
        data: { amount: 100, method: 'transfer', reference: 'STMT-E2E', idempotencyKey: `stmt-${Date.now()}` },
      })
    ).status(),
  ).toBe(201);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/clinics/${clinicId}`);
  const statement = page.locator('section', {
    has: page.getByRole('heading', { name: /Clinic statement|صورتحساب/ }),
  });
  await expect(statement.getByText(invoice.invoiceNumber)).toBeVisible({ timeout: 15000 });
  await expect(statement.getByText(/Outstanding: 140 USD/)).toBeVisible({ timeout: 15000 });

  const downloadPromise = page.waitForEvent('download', { timeout: 15000 });
  await statement.getByRole('button', { name: /Download CSV|دانلود CSV/ }).click();
  const download = await downloadPromise;
  expect(download.suggestedFilename()).toMatch(/^statement-.*\.csv$/);
  const path = await download.path();
  expect(path).toBeTruthy();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('Journey E: draft case cannot be billed; cross-org finance is blind', async ({
  page,
  request,
}) => {
  const seed = await seedOrg(request, `fneg-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId } = await acceptedCase(request, auth, seed.orgId, `n${Date.now() % 100000}`);

  // A second organization for the blindness checks.
  const other = await seedOrg(request, `fnegB-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };

  // Invoice the accepted case through the API (UI covers the same path above).
  const invoice = (await (
    await request.post(`${API}/orgs/${seed.orgId}/invoices`, {
      headers: auth,
      data: { caseId, dueDate: null, discountAmount: 0 },
    })
  ).json()) as { invoiceId: string; invoiceNumber: string };
  expect(invoice.invoiceId).toBeTruthy();

  // Cross-org: reads, payments, cancels, and foreign case references are all blind 404s.
  expect((await request.get(`${API}/invoices/${invoice.invoiceId}`, { headers: otherAuth })).status()).toBe(404);
  expect(
    (
      await request.post(`${API}/invoices/${invoice.invoiceId}/payments`, {
        headers: otherAuth,
        data: { amount: 10, method: null, reference: null, idempotencyKey: null },
      })
    ).status(),
  ).toBe(404);
  expect(
    (
      await request.post(`${API}/invoices/${invoice.invoiceId}/cancel`, {
        headers: otherAuth,
        data: { reason: 'hostile void attempt' },
      })
    ).status(),
  ).toBe(404);
  expect(
    (
      await request.post(`${API}/orgs/${other.orgId}/invoices`, {
        headers: otherAuth,
        data: { caseId, dueDate: null, discountAmount: 0 },
      })
    ).status(),
  ).toBe(404);
  const otherList = (await (
    await request.get(`${API}/orgs/${other.orgId}/invoices?page=1&pageSize=50`, { headers: otherAuth })
  ).json()) as { total: number };
  expect(otherList.total).toBe(0);

  // Draft cases are not billable: the API rejects them and the UI offers no dead button.
  const { clinicId, itemId } = await acceptedCase(request, auth, seed.orgId, `d${Date.now() % 100000}`);
  const draftCreated = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId,
        dentistId: null,
        patientRef: `DRAFT-${Date.now()}`,
        priority: 'Normal',
        dueDate: new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10),
        notes: null,
        lines: [
          { catalogItemId: itemId, tooth: '21', shade: 'A3', material: null, quantity: 1, notes: null },
        ],
      },
    })
  ).json()) as { caseId: string };
  expect(draftCreated.caseId).toBeTruthy();
  expect(
    (
      await request.post(`${API}/orgs/${seed.orgId}/invoices`, {
        headers: auth,
        data: { caseId: draftCreated.caseId, dueDate: null, discountAmount: 0 },
      })
    ).status(),
  ).toBe(409);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${draftCreated.caseId}`);
  const draftFinance = page.locator('section', {
    has: page.getByRole('heading', { name: /صورتحساب‌ها|Invoices|الفواتير|Rechnungen/ }),
  });
  await expect(
    draftFinance.getByText(/هنوز صورتحسابی ثبت نشده|No invoices yet|لا توجد فواتير|Noch keine Rechnungen/),
  ).toBeVisible({ timeout: 15000 });
  // No dead billing button on an ineligible case.
  await expect(
    draftFinance.getByRole('button', { name: /صورتحساب جدید|New invoice|فاتورة جديدة|Neue Rechnung/ }),
  ).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('forecast rejects an inverted date range without applying it', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `finrange-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  // The range control is a calendar popover (CalendarRangeSelect) with no raw
  // date inputs — day clicks can never invert the range (the calendar swaps),
  // so an inverted window can only arrive via a shared/bookmarked URL.
  await page.goto(`/org/${seed.orgId}/finance?from=2026-06-30&to=2026-06-01`);
  // Scope to the forecast form through its always-rendered <summary> (the
  // invoice ledger form has none); see finance-window.spec.ts.
  const forecastForm = page.locator('form').filter({ has: page.locator('summary') });
  const summary = forecastForm.locator('summary');
  // The validation error renders as an ErrorBox sibling of the forecast form,
  // so it is asserted page-wide rather than through the form locator.
  await expect(page.getByText('The start date must be before the end date.')).toBeVisible({ timeout: 15000 });
  await expect(forecastForm.getByRole('button', { name: 'Apply' })).toBeDisabled();
  // Restoring a valid range clears the error and re-enables Apply. The
  // popover anchors on the drafted from-date (June 2026); reselecting day 1
  // then day 30 drafts 06-01..06-30.
  await summary.click();
  const grid = page.getByRole('grid');
  await expect(grid).toBeVisible();
  await expect(grid).toHaveAccessibleName(/June 2026/);
  await grid.getByRole('button', { name: '1', exact: true }).click();
  await grid.getByRole('button', { name: '30', exact: true }).click();
  // Collapse the popover first: on narrow screens it overlays Apply.
  await summary.click();
  await expect(page.getByText('The start date must be before the end date.')).toHaveCount(0);
  await expect(forecastForm.getByRole('button', { name: 'Apply' })).toBeEnabled();
  expect(errors, 'console pageerrors').toEqual([]);
});
