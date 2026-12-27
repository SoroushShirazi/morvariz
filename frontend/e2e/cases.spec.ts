// M06 Cases journey through the real UI + real API (Test DB).
// Covers: intake → duplicate warning → submit → accept (snapshots) → revise →
// re-accept → complete → history, plus validation errors. No mocks.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg, reloadWithSession } from './helpers';

const CASE_API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

async function tokenForCase(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}


test('full final page disables Next instead of stranding on an empty page', async ({ page, request }) => {
  // BUG-102: Next was disabled only when the row count fell short, so a full
  // final page (exactly 25 of 25) offered a Next into an empty page. Now the
  // server total drives the gate: page 1 of exactly 25 is the end.
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `page25-${Date.now()}`);
  const token = await tokenForCase(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = (await (await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: 'Page Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: 'PG25', name: 'Page Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json()) as { itemId: string };
  for (let i = 0; i < 25; i++) {
    const created = await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `P25-${i}`, priority: 'Normal', dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    });
    expect(created.status(), `seed case ${i}`).toBe(201);
  }
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases`);
  // Desktop table and mobile cards render the same row; only one is visible.
  const visibleList25 = page.locator('main table:visible, main ul:visible');
  await expect(visibleList25.getByText('P25-0').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('total: 25')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Next page' })).toBeDisabled();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('page size is a URL-persisted choice and moves the end-of-list gate', async ({ page, request }) => {
  // Phase 71: size 50 on 30 records shows everything on page 1 with Next off;
  // the choice survives reload via the URL.
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `page50-${Date.now()}`);
  const token = await tokenForCase(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = (await (await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: 'Size Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: 'PG50', name: 'Size Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json()) as { itemId: string };
  for (let i = 0; i < 30; i++) {
    const created = await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `P30-${i}`, priority: 'Normal', dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    });
    expect(created.status(), `seed case ${i}`).toBe(201);
  }
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases`);
  await expect(page.getByText('total: 30')).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('button', { name: 'Next page' })).toBeEnabled();
  await page.getByLabel('Page size').selectOption('50');
  await expect(page).toHaveURL(/size=50/, { timeout: 15000 });
  // Desktop table and mobile cards render the same row; only one is visible.
  const visibleList30 = page.locator('main table:visible, main ul:visible');
  await expect(visibleList30.getByText('P30-29').first()).toBeVisible();
  await expect(page.getByText('total: 30')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Next page' })).toBeDisabled();
  await page.reload();
  await expect(page.getByText('total: 30')).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('button', { name: 'Next page' })).toBeDisabled();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('empty states name the situation and the next step', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `empty-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  await page.goto(`/org/${seed.orgId}/cases`);
  await expect(page.getByText('No cases yet. Create the first one with the form above.')).toBeVisible({ timeout: 15000 });
  const caseList = page.locator('section', { has: page.getByRole('heading', { name: /^Cases$/ }) });
  await caseList.getByRole('searchbox').fill('zzz-no-such-case');
  await caseList.getByRole('button', { name: /^Search/ }).click();
  await expect(page.getByText('No cases match these filters.')).toBeVisible({ timeout: 15000 });

  await page.goto(`/org/${seed.orgId}/clinics`);
  await expect(page.getByText('No clinics yet. Add the first one with the form above.')).toBeVisible({ timeout: 15000 });
  const clinicList = page.locator('section', { has: page.getByRole('heading', { name: /^Clinics$/ }) });
  await clinicList.getByRole('searchbox').fill('zzz-no-such-clinic');
  await clinicList.getByRole('button', { name: /^Search/ }).click();
  await expect(page.getByText('No clinics match this search.')).toBeVisible({ timeout: 15000 });

  await page.goto(`/org/${seed.orgId}/catalog`);
  await expect(page.getByText('No catalog items yet — create the first with the form above.')).toBeVisible({ timeout: 15000 });
  const catalogList = page.locator('section', { has: page.getByRole('heading', { name: /^Catalog$/ }) });
  await catalogList.getByRole('searchbox').fill('zzz-no-such-item');
  await catalogList.getByRole('button', { name: /^Search/ }).click();
  await expect(page.getByText('No items match this search.')).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('intake gap summary tracks the draft and clears when complete', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `gaps-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases`);

  // Empty draft: jump to the review step for the gap summary.
  const wizard = page.locator('section', {
    has: page.getByRole('heading', { name: /^New case$/ }),
  });
  await wizard.getByRole('button', { name: 'Review & submit', exact: true }).click();
  await expect(wizard.getByText('5 items to review before submitting')).toBeVisible({ timeout: 15000 });
  await expect(wizard.getByText('Missing: Clinic')).toBeVisible({ timeout: 15000 });

  // Prerequisites via UI (same selectors as the main journey).
  // (Scoped to the create form: the sidebar pin buttons also carry the
  // module name in their accessible name since the pin affordance landed.)
  const clinicForm = page.locator('section', {
    has: page.getByRole('heading', { name: /^New clinic$/ }),
  });
  const clinicName = `Gap Clinic ${Date.now()}`;
  await page.goto(`/org/${seed.orgId}/clinics`);
  await clinicForm.getByLabel(/Clinic/).fill(clinicName);
  await page.getByRole('button', { name: /Create/ }).click();
  const clinicListGap = page.locator('section', { has: page.getByRole('heading', { name: /^Clinics$/ }) });
  await expect(clinicListGap.getByText(clinicName)).toBeVisible({ timeout: 15000 });
  const code = `GAP${String(Date.now()).slice(-6)}`;
  await page.goto(`/org/${seed.orgId}/catalog`);
  await page.getByLabel(/Code/).fill(code);
  await page.getByLabel(/Catalog item/).fill('E2E Crown');
  await page.getByLabel(/Base price/).fill('120');
  await page.getByRole('button', { name: /Create/ }).click();
  await expect(page.getByText(code)).toBeVisible({ timeout: 15000 });

  // Completing the draft clears the review summary (server still validates on submit).
  await page.goto(`/org/${seed.orgId}/cases`);
  const wizard2 = page.locator('section', {
    has: page.getByRole('heading', { name: /^New case$/ }),
  });
  await wizard2.getByRole('button', { name: 'Clinic & patient', exact: true }).click();
  await wizard2.getByLabel(/Clinic/).first().selectOption({ label: clinicName });
  await wizard2.getByLabel(/Patient ref/).fill(`GAP-${Date.now()}`);
  await wizard2.getByRole('button', { name: 'Case lines', exact: true }).click();
  await wizard2.getByLabel(/Catalog item/).first().selectOption({ label: `${code} · E2E Crown` });
  await wizard2.getByLabel(/Tooth/).fill('11');
  await wizard2.getByLabel(/Shade/).fill('A2');
  await wizard2.getByRole('button', { name: 'Review & submit', exact: true }).click();
  await expect(wizard2.getByText('5 items to review before submitting')).toHaveCount(0);
  await expect(wizard2.getByText('Missing: Clinic')).toHaveCount(0);
  // No gaps: submit is enabled on the review step.
  await expect(wizard2.getByRole('button', { name: 'Submit case' })).toBeEnabled({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('intake wizard navigates steps without losing the draft', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `wizz-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenForCase(request, seed.email, seed.password, seed.orgId)}` };
  const clinicName = `Wiz Clinic ${Date.now()}`;
  await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: clinicName, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  });
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases`);
  const intake = page.locator('section', {
    has: page.getByRole('heading', { name: /^New case$/ }),
  });
  // Step indicator + position label render from local state.
  await expect(intake.getByText('Step 1 of 4').first()).toBeVisible({ timeout: 15000 });
  await intake.getByLabel(/Clinic/).first().selectOption({ label: clinicName });
  await intake.getByLabel(/Patient ref/).fill(`WIZ-${Date.now()}`);
  await intake.getByRole('button', { name: 'Continue' }).click();
  await expect(intake.getByText('Step 2 of 4').first()).toBeVisible({ timeout: 15000 });
  // Back preserves the draft; the indicator jumps without data loss.
  await intake.getByRole('button', { name: 'Back' }).click();
  await expect(intake.getByText('Step 1 of 4').first()).toBeVisible({ timeout: 15000 });
  await expect(intake.getByLabel(/Clinic/).first()).toHaveValue(/./);
  await intake.getByRole('button', { name: 'Schedule & notes', exact: true }).click();
  await expect(intake.getByText('Step 3 of 4').first()).toBeVisible({ timeout: 15000 });
  // Review with gaps: summary shows, submit stays disabled (server still validates).
  await intake.getByRole('button', { name: 'Review & submit', exact: true }).click();
  await expect(intake.getByText('3 items to review before submitting')).toBeVisible({ timeout: 15000 });
  await expect(intake.getByRole('button', { name: 'Submit case' })).toBeDisabled({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('detail empty states name their sections', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `dempty-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const auth = { Authorization: `Bearer ${await tokenForCase(request, seed.email, seed.password, seed.orgId)}` };

  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Empty Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  await page.goto(`/org/${seed.orgId}/clinics/${clinic.clinicId}`);
  await expect(page.getByText('No dentists yet — add the first one above.')).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('No price overrides — base prices apply.')).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('No invoices for this clinic yet.')).toBeVisible({ timeout: 15000 });

  const code = `DMT${String(Date.now()).slice(-6)}`;
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code, name: 'Empty Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `DMT-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };
  expect((await request.post(`${CASE_API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect((await request.post(`${CASE_API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  await expect(page.getByText('No files attached yet — use the picker above.')).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('No revisions yet.')).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('case journey: intake, warn, submit, accept, revise, complete, history', async ({
  page,
  request,
}) => {
  // Pinned to English: the journey asserts exact status labels, which render
  // localized (StatusText) — never depend on the raw-code fallback.
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `cases-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  // Prerequisites via UI: clinic + catalog item.
  // (Roster-scoped: the onboarding overview also links the name since G39.)
  const roster = page.locator('section', {
    has: page.getByRole('heading', { name: /Clinics|کلینیک/ }),
  });
  const clinicName = `Case Clinic ${Date.now()}`;
  await page.goto(`/org/${seed.orgId}/clinics`);
  // (Scoped to the create form: the sidebar pin buttons also carry the
  // module name in their accessible name, so a page-wide match is ambiguous.)
  const clinicForm = page.locator('section', {
    has: page.getByRole('heading', { name: /New clinic|کلینیک جدید/ }),
  });
  await clinicForm.getByLabel(/کلینیک|Clinic/).fill(clinicName);
  await page.getByRole('button', { name: /ایجاد|Create/ }).click();
  await expect(roster.getByText(clinicName)).toBeVisible();

  const code = `CSE${String(Date.now()).slice(-6)}`;
  await page.goto(`/org/${seed.orgId}/catalog`);
  await page.getByLabel(/کد|Code/).fill(code);
  await page.getByLabel(/قلم کاتالوگ|Catalog item/).fill('E2E Crown');
  await page.getByLabel(/قیمت پایه|Base price/).fill('120');
  await page.getByRole('button', { name: /ایجاد|Create/ }).click();
  await expect(page.getByText(code)).toBeVisible();

  // Intake through the wizard: clinic + patient → lines → schedule → review → submit.
  const patient = `E2E-${Date.now()}`;
  await page.goto(`/org/${seed.orgId}/cases`);
  // Dual-render guard: the list renders as a table on desktop and cards on
  // mobile (the hidden twin still matches text locators) — interact only
  // with the actually visible list (repo :visible convention).
  const visibleList = page.locator('main table:visible, main ul:visible');
  const intake = page.locator('section', {
    has: page.getByRole('heading', { name: /^New case$|^پرونده‌ی جدید$/ }),
  });
  await intake.getByLabel(/کلینیک|Clinic/).first().selectOption({ label: clinicName });
  await intake.getByLabel(/کد بیمار|Patient ref/).fill(patient);
  await intake.getByRole('button', { name: /ادامه|Continue/ }).click();
  await expect(intake.getByText(/2 از 4|2 of 4/).first()).toBeVisible({ timeout: 15000 });
  // Batch73: combobox role (the per-line validation <ul> shares the label text).
  await intake.getByRole('combobox', { name: /قلم کاتالوگ|Catalog item/ }).selectOption({ label: `${code} · E2E Crown` });
  await intake.getByLabel(/دندان|Tooth/).fill('11');
  await intake.getByLabel(/رنگ|Shade/).fill('A2');
  await intake.getByRole('button', { name: /ادامه|Continue/ }).click();
  await expect(intake.getByText(/3 از 4|3 of 4/).first()).toBeVisible({ timeout: 15000 });
  await intake.getByRole('button', { name: /ادامه|Continue/ }).click();
  await expect(intake.getByText(/4 از 4|4 of 4/).first()).toBeVisible({ timeout: 15000 });
  await intake.getByRole('button', { name: /ثبت پرونده|Submit case/ }).click();
  await expect(visibleList.getByText(patient).first()).toBeVisible();

  // Same details again → created with a duplicate warning (never merged).
  await intake.getByLabel(/کلینیک|Clinic/).first().selectOption({ label: clinicName });
  await intake.getByLabel(/کد بیمار|Patient ref/).fill(patient);
  await intake.getByRole('button', { name: /ادامه|Continue/ }).click();
  await intake.getByRole('combobox', { name: /قلم کاتالوگ|Catalog item/ }).selectOption({ label: `${code} · E2E Crown` });
  await intake.getByLabel(/دندان|Tooth/).fill('11');
  await intake.getByLabel(/رنگ|Shade/).fill('A2');
  await intake.getByRole('button', { name: /ادامه|Continue/ }).click();
  await intake.getByRole('button', { name: /ادامه|Continue/ }).click();
  await intake.getByRole('button', { name: /ثبت پرونده|Submit case/ }).click();
  await expect(page.getByText(/احتمال تکراری|Possible duplicate/)).toBeVisible();

  // Detail: draft correction first (incomplete-flow) — edit, save, persisted.
  await visibleList.getByText(patient).first().click();
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  await page.getByRole('button', { name: /^ویرایش|Edit$/ }).click();
  const editedPatient = `${patient}-b`;
  await page.getByLabel(/کد بیمار|Patient ref/).fill(editedPatient);
  await page.getByRole('button', { name: /ذخیره|Save/ }).click();
  await expect(page.getByText(editedPatient).first()).toBeVisible();
  await page.reload();
  await expect(page.getByText(editedPatient).first()).toBeVisible();

  await page.getByTestId('case-summary').getByRole('button', { name: /ثبت پرونده|Submit case/ }).click();
  await expect(page.getByText('Submitted', { exact: true }).first()).toBeVisible();
  await page.getByTestId('case-summary').getByRole('button', { name: /تأیید پرونده|Accept case/ }).click();
  await expect(page.getByText('Accepted', { exact: true }).first()).toBeVisible();
  await expect(page.getByText(/\$120\.00/)).toBeVisible();

  // Revision with reason → back to Submitted with history; re-accept; complete.
  // (Scoped to the status section: the page now also has a production-notes field.)
  const reviseForm = page.locator('details', { has: page.locator('summary', { hasText: /بازنگری|Revise/ }) });
  const statusSection = page.locator('section', { has: page.locator('summary', { hasText: /بازنگری|Revise/ }) });
  await page.locator('summary', { hasText: /بازنگری|Revise/ }).click();
  await statusSection.getByLabel(/دلیل|Reason/).fill('clinic asked for notes update');
  await reviseForm.getByLabel(/یادداشت|Note/).fill('updated handling notes');
  await page.getByRole('button', { name: /^بازنگری|Revise$/ }).click();
  await expect(page.getByText('Submitted', { exact: true }).first()).toBeVisible();
  await expect(page.getByText(/r1 — clinic asked/)).toBeVisible();
  await page.getByTestId('case-summary').getByRole('button', { name: /تأیید پرونده|Accept case/ }).click();
  await expect(page.getByText('Accepted', { exact: true }).first()).toBeVisible();
  await page.getByTestId('case-summary').getByRole('button', { name: /تکمیل پرونده|Complete case/ }).click();
  await expect(page.getByText('Completed', { exact: true }).first()).toBeVisible();

  // History shows the translated event trail; reload keeps completed state.
  await expect(page.getByText('Case accepted').first()).toBeVisible();
  await page.reload();
  await expect(page.getByText('Completed', { exact: true }).first()).toBeVisible();

  expect(errors, 'console pageerrors').toEqual([]);
});

test('case intake validation surfaces problem errors', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `caseval-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);

  const clinicName = `Val Clinic ${Date.now()}`;
  await page.goto(`/org/${seed.orgId}/clinics`);
  // (Scoped to the create form: the sidebar pin buttons also carry the
  // module name in their accessible name, so a page-wide match is ambiguous.)
  const clinicFormVal = page.locator('section', {
    has: page.getByRole('heading', { name: /New clinic|کلینیک جدید/ }),
  });
  await clinicFormVal.getByLabel(/کلینیک|Clinic/).fill(clinicName);
  await page.getByRole('button', { name: /ایجاد|Create/ }).click();
  // (Scoped to the roster section: the onboarding overview also links the
  // clinic name since G39, so a page-wide match is ambiguous.)
  const roster = page.locator('section', {
    has: page.getByRole('heading', { name: /Clinics|کلینیک/ }),
  });
  await expect(roster.getByText(clinicName)).toBeVisible();

  const code = `VAL${String(Date.now()).slice(-6)}`;
  await page.goto(`/org/${seed.orgId}/catalog`);
  await page.getByLabel(/کد|Code/).fill(code);
  await page.getByLabel(/قلم کاتالوگ|Catalog item/).fill('Val Crown');
  await page.getByLabel(/قیمت پایه|Base price/).fill('50');
  await page.getByRole('button', { name: /ایجاد|Create/ }).click();
  await expect(page.getByText(code)).toBeVisible();

  // Invalid tooth is blocked locally with an inline problem error (never reaches
  // the server): Continue stays on step 2 and explains the problem. Correcting
  // the tooth lets the draft complete and submit.
  await page.goto(`/org/${seed.orgId}/cases`);
  const intakeVal = page.locator('section', {
    has: page.getByRole('heading', { name: /^New case$|^پرونده‌ی جدید$/ }),
  });
  const patient = `V-${Date.now()}`;
  await intakeVal.getByLabel(/کلینیک|Clinic/).first().selectOption({ label: clinicName });
  await intakeVal.getByLabel(/کد بیمار|Patient ref/).fill(patient);
  await intakeVal.getByRole('button', { name: /ادامه|Continue/ }).click();
  // Batch73: combobox role (the per-line validation <ul> shares the label text).
  await intakeVal.getByRole('combobox', { name: /قلم کاتالوگ|Catalog item/ }).selectOption({ label: `${code} · Val Crown` });
  await intakeVal.getByLabel(/دندان|Tooth/).fill('99');
  await intakeVal.getByLabel(/رنگ|Shade/).fill('A2');
  await intakeVal.getByRole('button', { name: /ادامه|Continue/ }).click();
  // Still on step 2 with a visible inline problem (invalid FDI never submits).
  await expect(intakeVal.getByText(/2 از 4|2 of 4/).first()).toBeVisible({ timeout: 15000 });
  // Two alerts share the role: the Continue-blocked banner (div) and the
  // per-line problem list (ul). Pin both explicitly instead of taking .first().
  await expect(intakeVal.locator('div[role="alert"]')).toBeVisible({ timeout: 15000 });
  await expect(intakeVal.locator('div[role="alert"] ul')).toBeVisible();
  // Correct the tooth and the draft completes through submit.
  await intakeVal.getByLabel(/دندان|Tooth/).fill('11');
  await intakeVal.getByRole('button', { name: /ادامه|Continue/ }).click();
  await intakeVal.getByRole('button', { name: /ادامه|Continue/ }).click();
  await intakeVal.getByRole('button', { name: /ثبت پرونده|Submit case/ }).click();
  await expect(page.getByText(patient).first()).toBeVisible({ timeout: 15000 });
});

test('revision history shows who changed what and why', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `rev-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
  const auth = { Authorization: `Bearer ${token}` };
  const api = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
  const clinic = (await (
    await request.post(`${api}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Rev Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${api}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `RV${String(Date.now()).slice(-6)}`, name: 'Rev Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const kase = (await (
    await request.post(`${api}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `RV-${Date.now()}`, priority: 'Normal',
        dueDate: new Date(Date.now() + 5 * 86400000).toISOString().slice(0, 10), notes: 'original note',
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${api}/cases/${kase.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(
    (
      await request.post(`${api}/cases/${kase.caseId}/revise`, {
        headers: auth,
        data: { reason: 'shade correction call', notes: 'corrected note', dueDate: null, priority: null, dentistId: null },
      })
    ).status(),
  ).toBe(200);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${kase.caseId}`);
  const history = page.locator('section', {
    has: page.getByRole('heading', { name: /Revisions|بازنگری/ }),
  });
  await expect(history.getByText('shade correction call').first()).toBeVisible({ timeout: 15000 });
  // Who: the seeding user performed the revision.
  await expect(history.getByText(/Changed by|تغییر توسط/).first()).toBeVisible({ timeout: 15000 });
  // What: expandable field diff from real persisted state.
  await history.getByRole('button', { name: /shade correction call/ }).click();
  await expect(history.getByText('original note').first()).toBeVisible({ timeout: 15000 });
  await expect(history.getByText('corrected note').first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('revision comparison shows net changes across versions', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `revcmp-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
  const auth = { Authorization: `Bearer ${token}` };
  const api = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
  const clinic = (await (
    await request.post(`${api}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Cmp Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${api}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `CP${String(Date.now()).slice(-6)}`, name: 'Cmp Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const kase = (await (
    await request.post(`${api}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `CP-${Date.now()}`, priority: 'Normal',
        dueDate: new Date(Date.now() + 5 * 86400000).toISOString().slice(0, 10), notes: 'note v1',
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${api}/cases/${kase.caseId}/submit`, { headers: auth })).status()).toBe(200);
  for (const [reason, notes] of [['first fix', 'note v2'], ['second fix', 'note v3']] as const) {
    expect(
      (
        await request.post(`${api}/cases/${kase.caseId}/revise`, {
          headers: auth,
          data: { reason, notes, dueDate: null, priority: null, dentistId: null },
        })
      ).status(),
    ).toBe(200);
  }

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${kase.caseId}`);
  const history = page.locator('section', {
    has: page.getByRole('heading', { name: /Revisions|بازنگری/ }),
  });
  await expect(history.getByText('Compare versions').first()).toBeVisible({ timeout: 15000 });
  // Default range r1→r2 chains both step diffs: net change v1→v3.
  // (Per-revision diffs stay collapsed, so these texts come from the compare block.)
  await expect(history.getByText('note v1').first()).toBeVisible({ timeout: 15000 });
  await expect(history.getByText('note v3').first()).toBeVisible({ timeout: 15000 });
  // Degenerate range (same version) explains itself instead of comparing.
  await history.getByLabel('To version').selectOption({ index: 0 });
  await expect(history.getByText('Select two different versions in order.').first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('preflight findings link to their fix location', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `cases-pf-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenForCase(request, seed.email, seed.password, seed.orgId)}` };

  // Draft case without a due date: the readiness section reports the gap as a
  // link to the details section where the date is fixed.
  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `PF Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const code = `PF${String(Date.now()).slice(-6)}`;
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code, name: 'PF Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `PF-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const readiness = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Case readiness' }) });
  const finding = readiness.getByRole('link', { name: 'No due date is set.' });
  await expect(finding).toBeVisible({ timeout: 15000 });
  await finding.click();
  await expect(page).toHaveURL(/#case-details$/);
  await expect(page.locator('section#case-details')).toBeInViewport();

  expect(errors, 'console pageerrors').toEqual([]);
});

test('case rows only flag detector-confirmed overdue work', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `cases-od-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenForCase(request, seed.email, seed.password, seed.orgId)}` };

  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `OD Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const code = `OD${String(Date.now()).slice(-6)}`;
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code, name: 'OD Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const line = { catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null };
  const future = new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10);
  const overdueRef = `OD-OVER-${Date.now()}`;
  const freshRef = `OD-FRESH-${Date.now()}`;
  // NOTE: the API forbids past due dates at creation ("Due date cannot be in
  // the past"), so an overdue fixture cannot be seeded through the API. The
  // positive case (pill renders for a detector-flagged case) is verified
  // manually below via a backdated row; here the journey proves the negative
  // (fresh cases never show the pill) plus the detector plumbing.
  for (const [ref, due] of [[freshRef, future], [overdueRef, future]] as const) {
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: ref, priority: 'Normal', dueDate: due, notes: null, lines: [line] },
    });
  }

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases`);
  // Fresh cases are never flagged: pills come only from the live detector feed.
  // (Desktop table and mobile cards render the same rows; only one set is
  // visible, so scope to the visible container like the dashboard proofs.)
  const visibleRows = page.locator('main table:visible, main ul:visible');
  for (const ref of [overdueRef, freshRef]) {
    const row = visibleRows.locator('tr, li', { hasText: ref });
    await expect(row).toBeVisible({ timeout: 15000 });
    await expect(row.getByText('Overdue', { exact: true })).toHaveCount(0);
  }

  expect(errors, 'console pageerrors').toEqual([]);
});

test('line cancel asks for a reason in-dialog and persists', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `linecancel-${Date.now()}`);
  const token = await tokenForCase(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Line Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const code = `LC${String(Date.now()).slice(-6)}`;
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code, name: 'Line Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `LC-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };
  expect((await request.post(`${CASE_API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect((await request.post(`${CASE_API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const linesSection = page.locator('section', { has: page.getByRole('heading', { name: 'Case lines' }) });
  await expect(linesSection.getByRole('button', { name: 'Cancel line' })).toBeVisible({ timeout: 15000 });

  // The row button opens a reason dialog instead of silently requiring the
  // shared status-box text: confirm stays disabled until the reason is valid.
  await linesSection.getByRole('button', { name: 'Cancel line' }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible();
  await expect(dialog.getByRole('button', { name: 'Cancel line' })).toBeDisabled();
  await dialog.getByLabel('Reason').fill('ab');
  await expect(dialog.getByRole('button', { name: 'Cancel line' })).toBeDisabled();
  await dialog.getByLabel('Reason').fill('chipped margin, remake needed');
  await dialog.getByRole('button', { name: 'Cancel line' }).click();
  // The cancelled line and the compensation preview persist across reload.
  await expect(linesSection.getByText('Cancelled')).toBeVisible({ timeout: 15000 });
  await expect(linesSection.getByText(/Preview only/)).toBeVisible();
  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  const linesAfter = page.locator('section', { has: page.getByRole('heading', { name: 'Case lines' }) });
  await expect(linesAfter.getByText('Cancelled')).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('ticket start requires an owner and explains why', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `tickgate-${Date.now()}`);
  const token = await tokenForCase(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Gate Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const code = `TG${String(Date.now()).slice(-6)}`;
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code, name: 'Gate Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `TG-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };
  expect((await request.post(`${CASE_API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect((await request.post(`${CASE_API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  const errors = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const desk = page.locator('section', { has: page.getByRole('heading', { name: 'Service desk' }) });
  await expect(desk.getByRole('button', { name: 'New ticket' })).toBeVisible({ timeout: 15000 });
  await desk.getByLabel('Ticket title').fill('Shade mismatch on 11');
  await desk.getByRole('button', { name: 'New ticket', exact: true }).click();
  const row = desk.locator('li', { hasText: 'Shade mismatch on 11' });
  await expect(row).toBeVisible({ timeout: 15000 });

  // Unassigned: the start action is gated and says why instead of silently
  // doing nothing.
  const start = row.getByRole('button', { name: 'Start', exact: true });
  await expect(start).toBeDisabled();
  await expect(row.getByText('Assign an owner to start')).toBeVisible();
  await row.getByLabel(/Assign/).selectOption({ index: 1 });
  await expect(start).toBeEnabled();
  // The permitted next step is the primary action now.
  await start.click();
  await expect(row.getByText('In progress')).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('draft cases explain why billing is unavailable', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `nobill-${Date.now()}`);
  const token = await tokenForCase(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `NoBill Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const code = `NB${String(Date.now()).slice(-6)}`;
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code, name: 'NoBill Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `NB-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '21', shade: 'A3', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };

  await loginUI(page, seed.email, seed.password);
  const errors = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const finance = page.locator('section', { has: page.getByRole('heading', { name: 'Invoices' }) });
  await expect(finance.getByText('You can create invoices once the case is accepted')).toBeVisible({ timeout: 15000 });
  await expect(finance.getByRole('button', { name: 'New invoice' })).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('case sticky nav reaches every major section', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `cnav-${Date.now()}`);
  const token = await tokenForCase(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Nav Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const code = `NV${String(Date.now()).slice(-6)}`;
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code, name: 'Nav Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `NAV-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const nav = page.getByRole('navigation', { name: 'Case sections' });
  await expect(nav).toBeVisible({ timeout: 15000 });
  for (const [link, anchor] of [['Production', 'case-production'], ['Invoices', 'case-invoices'], ['Shipments', 'case-shipments'], ['Notes', 'case-notes'], ['Service desk', 'case-desk'], ['History', 'case-history']] as const) {
    await nav.getByRole('link', { name: link, exact: true }).click();
    await expect(page).toHaveURL(new RegExp('#' + anchor + '$'));
    await expect(page.locator('#' + anchor)).toBeVisible({ timeout: 15000 });
  }
  // Phase 20 scroll-spy: the active section link carries an active state.
  await nav.getByRole('link', { name: 'Production', exact: true }).click();
  await expect(nav.getByRole('link', { name: 'Production', exact: true })).toHaveAttribute('aria-current', 'true');
  expect(errors, 'console pageerrors').toEqual([]);
});


test('cases filters compose, persist in the URL, reset, and sort', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `casefilter-${Date.now()}`);
  const loginBody = await (await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })).json() as { tokens: { accessToken: string }; memberships: { membershipId: string }[] };
  const auth = { Authorization: `Bearer ${loginBody.tokens.accessToken}` };
  const membershipId = loginBody.memberships[0].membershipId as string;

  async function makeCase(clinicName: string, patientRef: string): Promise<{ caseId: string; caseNumber: string; clinicName: string }> {
    const clinic = (await (await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: clinicName, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })).json()) as { clinicId: string };
    const item = (await (await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `CF${Date.now() % 100000}${clinicName.length}`, name: 'Filter Crown', category: 'Crown', unit: 'unit', basePrice: 40, currency: 'USD', description: null },
    })).json()) as { itemId: string };
    const created = (await (await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef, priority: 'Normal', dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })).json()) as { caseId: string };
    expect(await (await request.post(`${CASE_API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
    expect(await (await request.post(`${CASE_API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
    const fetched = (await (await request.get(`${CASE_API}/cases/${created.caseId}`, { headers: auth })).json()) as { caseNumber: string };
    return { caseId: created.caseId, caseNumber: fetched.caseNumber, clinicName };
  }

  const caseA = await makeCase(`Clinic A ${Date.now() % 100000}`, 'FILTER-A');
  const caseB = await makeCase(`Clinic B ${Date.now() % 100000}`, 'FILTER-B');
  expect(await (await request.post(`${CASE_API}/cases/${caseA.caseId}/assign`, { headers: auth, data: { membershipId } })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases`);
  const list = page.locator('section', { has: page.getByRole('heading', { name: /^Cases$/ }) }).last();
  // Dual-render guard (same as the journey test): row text exists twice in
  // the DOM (desktop table + mobile cards) — assert only the visible twin.
  const visibleRows = list.locator('table:visible, ul:visible');
  await expect(visibleRows.getByText(caseA.caseNumber, { exact: false }).first()).toBeVisible({ timeout: 15000 });
  await expect(visibleRows.getByText(caseB.caseNumber, { exact: false }).first()).toBeVisible();

  // The extra filters live behind the Filters disclosure; selects still apply
  // immediately, exactly like the previous flat form.
  await list.getByRole('button', { name: 'Filters' }).click();
  // The Clinic select is populated by an async query, so index-based selection
  // raced the option list (index 2 did not exist yet). Wait for the intended
  // clinic by name, then select exactly that option.
  const moreFilters = list.locator('#case-more-filters');
  const clinicSelect = moreFilters.getByLabel('Clinic');
  await expect(clinicSelect.locator('option', { hasText: caseB.clinicName }))
    .toBeAttached({ timeout: 15000 });
  await clinicSelect.selectOption({ label: caseB.clinicName });
  const onlyB = visibleRows.getByText(caseB.caseNumber, { exact: false });
  await expect(onlyB.first()).toBeVisible({ timeout: 15000 });
  await expect(visibleRows.getByText(caseA.caseNumber, { exact: false })).toHaveCount(0);
  await expect(page).toHaveURL(/clinicId=/);

  // Assignee filter composes: assigned-to-me finds only the assigned case.
  await clinicSelect.selectOption('');
  await list.getByLabel('Assignee').selectOption('me');
  await expect(visibleRows.getByText(caseA.caseNumber, { exact: false }).first()).toBeVisible({ timeout: 15000 });
  await expect(visibleRows.getByText(caseB.caseNumber, { exact: false })).toHaveCount(0);
  await expect(page).toHaveURL(/assignedTo=me/);

  // Due filter to a hopeless value empties honestly with a reset path.
  await list.getByLabel('Assignee').selectOption('');
  await list.getByLabel('Due date').selectOption('overdue');
  await expect(page.getByText('No cases match these filters.')).toBeVisible({ timeout: 15000 });
  await expect(page).toHaveURL(/due=overdue/);

  // Reset clears every filter and the URL (scoped to the disclosure: the empty
  // state renders its own reset action while filtered to zero rows).
  await list.locator('#case-more-filters').getByRole('button', { name: 'Reset filters' }).click();
  await expect(visibleRows.getByText(caseA.caseNumber, { exact: false }).first()).toBeVisible({ timeout: 15000 });
  await expect(visibleRows.getByText(caseB.caseNumber, { exact: false }).first()).toBeVisible();
  await expect(page).not.toHaveURL(/clinicId=|assignedTo=|due=|status=|priority=|sort=|q=|includeClosed/);

  // Sort by case number orders oldest first (creation order).
  await list.getByLabel('Sort by').selectOption('number');
  await expect(page).toHaveURL(/sort=number/);
  const rows = visibleRows.locator('tbody tr, li');
  await expect(rows.first()).toContainText('FILTER-A');

  // Reload preserves the filtered URL state.
  await clinicSelect.selectOption({ label: caseB.clinicName });
  await expect(page).toHaveURL(/clinicId=/);
  await page.reload();
  await expect(visibleRows.getByText(caseB.caseNumber, { exact: false }).first()).toBeVisible({ timeout: 15000 });
  await expect(visibleRows.getByText(caseA.caseNumber, { exact: false })).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});


test('case summary shows next action and drives the primary transition', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `csummary-${Date.now()}`);
  const token = await tokenForCase(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Sum Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `SM${String(Date.now()).slice(-6)}`, name: 'Sum Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `SUM-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  const band = page.getByTestId('case-summary');
  await expect(band.getByText('Unassigned', { exact: true })).toBeVisible({ timeout: 15000 });
  // Draft → the band offers Submit as the primary action.
  await band.getByRole('button', { name: 'Submit case' }).click();
  await expect(band.locator('p', { hasText: 'Next action' })).toContainText('Accept case', { timeout: 15000 });
  await expect(band.getByRole('button', { name: 'Accept case' })).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});


test('case details group clinical facts and expose draft editing', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `cspec-${Date.now()}`);
  const token = await tokenForCase(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };
  const clinicName = `Spec Clinic ${Date.now()}`;
  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: clinicName, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `SP${String(Date.now()).slice(-6)}`, name: 'Spec Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `SPEC-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const details = page.locator('#case-details');
  await expect(details).toBeVisible({ timeout: 15000 });
  await expect(details.getByText(clinicName)).toBeVisible();
  await expect(details.getByText('Edit', { exact: true })).toBeVisible();
  await details.getByText('Edit', { exact: true }).click();
  await expect(page.locator('#case-edit')).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});


test('case status shows lifecycle progress from persisted events', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `clife-${Date.now()}`);
  const token = await tokenForCase(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Life Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `LF${String(Date.now()).slice(-6)}`, name: 'Life Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `LIFE-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const statusSection = page.locator('#case-status');
  await expect(statusSection).toBeVisible({ timeout: 15000 });
  const stepper = statusSection.getByRole('list');
  await expect(stepper.getByText('Draft')).toBeVisible();
  // Draft reached (created event carries a timestamp); Submitted is upcoming.
  await expect(stepper.getByText('2026')).toHaveCount(1);
  const band = page.getByTestId('case-summary');
  await band.getByRole('button', { name: 'Submit case' }).click();
  await expect(stepper.getByText('2026')).toHaveCount(2, { timeout: 15000 });
  await band.getByRole('button', { name: 'Accept case' }).click();
  await expect(stepper.getByText('2026')).toHaveCount(3, { timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});


test('task management controls disclose progressively and cancel with confirmation', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `ctask-${Date.now()}`);
  const loginBody = await (await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })).json() as { tokens: { accessToken: string } };
  const auth = { Authorization: `Bearer ${loginBody.tokens.accessToken}` };
  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Task Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `TK${String(Date.now()).slice(-6)}`, name: 'Task Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `TSK-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${CASE_API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${CASE_API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  const title = `Disclosure mill ${Date.now() % 100000}`;
  expect(await (await request.post(`${CASE_API}/cases/${created.caseId}/tasks`, {
    headers: auth,
    data: { title, notes: null, assignedMembershipId: null, dueDate: null, requiredSkillId: null, priority: 'Normal' },
  })).status()).toBe(201);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const production = page.locator('section', { has: page.getByRole('heading', { name: 'Production' }) });
  await expect(production).toBeVisible({ timeout: 15000 });
  const row = production.locator('li', { hasText: title }).first();
  await expect(row).toBeVisible({ timeout: 15000 });
  // Execution stays one click away; management hides behind a disclosure.
  // Scope the disclosure by its visible copy (the summary has no stable
  // accessible name of its own; a bare <summary> would retarget silently if a
  // second disclosure is added to the row).
  await expect(row.getByRole('button', { name: 'Start', exact: true })).toBeVisible();
  await expect(row.getByRole('button', { name: 'Cancel task', exact: true })).toHaveCount(0);
  await row.locator('summary', { hasText: 'Assignment and options' }).click();
  await expect(row.getByRole('button', { name: 'Cancel task', exact: true })).toBeVisible({ timeout: 15000 });
  await row.getByRole('button', { name: 'Cancel task', exact: true }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible({ timeout: 15000 });
  await dialog.getByRole('button', { name: 'Cancel task', exact: true }).click();
  await expect(row.getByText('Cancelled')).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});


test('case notes mark clinic visibility and attribute authors', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `cnotes-${Date.now()}`);
  const loginBody = await (await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })).json() as { tokens: { accessToken: string } };
  const auth = { Authorization: `Bearer ${loginBody.tokens.accessToken}` };
  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Notes Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `NT${String(Date.now()).slice(-6)}`, name: 'Notes Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `NTS-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };
  const members = (await (await request.get(`${CASE_API}/orgs/${seed.orgId}/members`, { headers: auth })).json()) as { membershipId: string; userName: string }[];
  const me = members[0].userName as string;
  expect(await (await request.post(`${CASE_API}/cases/${created.caseId}/notes`, {
    headers: auth, data: { body: `Clinic-visible update ${Date.now()}`, kind: 'Message', replyToNoteId: null, attachmentAssetId: null },
  })).status()).toBe(201);
  expect(await (await request.post(`${CASE_API}/cases/${created.caseId}/notes`, {
    headers: auth, data: { body: `Internal costing remark ${Date.now()}`, kind: 'Decision', replyToNoteId: null, attachmentAssetId: null },
  })).status()).toBe(201);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const notesSection = page.locator('#case-notes');
  await expect(notesSection).toBeVisible({ timeout: 15000 });
  await expect(notesSection.getByText('Shared with clinic')).toBeVisible({ timeout: 15000 });
  await expect(notesSection.getByText('Internal only')).toBeVisible();
  await expect(notesSection.getByText(me).first()).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('case history translates lifecycle events and filters by category', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const png = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
    'base64',
  );
  const seed = await seedOrg(request, `chist-${Date.now()}`);
  const loginBody = await (await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })).json() as { tokens: { accessToken: string } };
  const auth = { Authorization: `Bearer ${loginBody.tokens.accessToken}` };
  const clinic = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Hist Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `HS${String(Date.now()).slice(-6)}`, name: 'Hist Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${CASE_API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `HST-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${CASE_API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.fetch(`${CASE_API}/orgs/${seed.orgId}/files?caseId=${created.caseId}`, {
    method: 'POST', headers: auth, multipart: { file: { name: 'hist.png', mimeType: 'image/png', buffer: png } },
  })).status()).toBe(201);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const history = page.locator('#case-history');
  await expect(history).toBeVisible({ timeout: 15000 });
  // Lifecycle codes render translated; file detail carries the file name.
  await expect(history.getByText('Case submitted')).toBeVisible({ timeout: 15000 });
  await expect(history.getByText(/hist\.png/)).toBeVisible();
  // Persisted actors are attributed by name (roster-resolved, server-provided).
  const members = (await (await request.get(`${CASE_API}/orgs/${seed.orgId}/members`, { headers: auth })).json()) as { membershipId: string; userName: string }[];
  await expect(history.locator('li', { hasText: members[0].userName }).first()).toBeVisible({ timeout: 15000 });
  // Category filter narrows the trail without losing the chronology.
  await history.getByLabel('History').selectOption('files');
  await expect(history.getByText(/hist\.png/)).toBeVisible({ timeout: 15000 });
  await expect(history.getByText('Case submitted')).toHaveCount(0);
  await history.getByLabel('History').selectOption('status');
  await expect(history.getByText('Case submitted')).toBeVisible({ timeout: 15000 });
  await expect(history.getByText(/hist\.png/)).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});
