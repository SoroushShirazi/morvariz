// G05 exception center through the real UI + API (Test DB): a troubled lab
// shows rule-based attention groups with working deep links; a healthy lab
// shows the calm state. No fabricated figures, no AI claims.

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
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}

test('attention section flags a stalled case with a working deep link', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `exc-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Exc Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `EX${String(Date.now()).slice(-6)}`, name: 'Exc Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  // Due today keeps intake validation honest (past dues are rejected at intake).
  // The stalled-production detector is deterministic here: accepted, zero tasks.
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `EXC-${Date.now()}`, priority: 'Normal',
        dueDate: new Date().toISOString().slice(0, 10), notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);

  const attention = page.locator('section', {
    has: page.getByRole('heading', { name: /Needs attention|نیازمند اقدام/ }),
  });
  // Stalled production fires deterministically (accepted, zero open tasks).
  await expect(attention.getByText(/Stalled production|تولید متوقف/)).toBeVisible({ timeout: 15000 });
  // The stalled item links straight to the real case.
  await attention.getByRole('link').first().click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases/${created.caseId}`), {
    timeout: 15000,
  });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('quality strip reports fail rate, defects, and linked failures', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `qc-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `QC Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `QC${String(Date.now()).slice(-6)}`, name: 'QC Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `QC-${Date.now()}`, priority: 'Normal',
        dueDate: new Date().toISOString().slice(0, 10), notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  const fetched = (await (
    await request.get(`${API}/cases/${created.caseId}`, { headers: auth })
  ).json()) as { caseNumber: string };
  expect(
    await (
      await request.post(`${API}/cases/${created.caseId}/inspections`, {
        headers: auth, data: { taskId: null, verdict: 'Fail', reason: 'Chipped margin QC' },
      })
    ).status(),
  ).toBe(201);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);
  const quality = page.locator('section', {
    has: page.getByRole('heading', { name: /Quality|کیفیت/ }),
  });
  await expect(quality.getByText('100%').first()).toBeVisible({ timeout: 15000 });
  // The defect shows both in top defects and in the linked recent failure.
  await expect(quality.getByText('Chipped margin QC').first()).toBeVisible({ timeout: 15000 });
  await quality.getByRole('link', { name: new RegExp(fetched.caseNumber) }).click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases/${created.caseId}`), {
    timeout: 15000,
  });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('feedback submits scores, lists them, and flags low scores for follow-up', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `fb-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Fb Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `FB${String(Date.now()).slice(-6)}`, name: 'Fb Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `FB-${Date.now()}`, priority: 'Normal',
        dueDate: new Date().toISOString().slice(0, 10), notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const feedback = page.locator('section', {
    has: page.getByRole('heading', { name: /Feedback|بازخورد/ }),
  });
  await expect(feedback.getByText(/No feedback yet|هنوز بازخورد/)).toBeVisible({ timeout: 15000 });

  await feedback.getByLabel(/Score|امتیاز/).selectOption('2');
  await feedback.getByLabel(/Proof note|یادداشت رسید/).fill('Shade slightly off');
  await feedback.getByRole('button', { name: /Send|ارسال/ }).click();
  await expect(feedback.getByText('Shade slightly off')).toBeVisible({ timeout: 15000 });

  // A 2-star score flags the case for human follow-up on the dashboard.
  await page.goto(`/org/${seed.orgId}`);
  const attention = page.locator('section', {
    has: page.getByRole('heading', { name: /Needs attention|نیازمند اقدام/ }),
  });
  await expect(attention.getByText(/Unhappy customers|مشتریان ناراضی/)).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('attention flags a rework spike with case deep links', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `excspike-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Spike Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `SP${String(Date.now()).slice(-6)}`, name: 'Spike Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `SPK-${Date.now()}`, priority: 'Normal',
        dueDate: new Date().toISOString().slice(0, 10), notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  // Three failed inspections + three rework tasks inside 7 days: stated spike rule.
  for (let i = 1; i <= 3; i++) {
    const insp = (await (
      await request.post(`${API}/cases/${created.caseId}/inspections`, {
        headers: auth, data: { taskId: null, verdict: 'Fail', reason: `Spike defect ${i}` },
      })
    ).json()) as { inspectionId?: string; InspectionId?: string };
    const inspectionId = insp.inspectionId ?? insp.InspectionId;
    expect(inspectionId, 'inspection id').toBeTruthy();
    expect(
      (
        await request.post(`${API}/cases/${created.caseId}/inspections/${inspectionId}/rework`, {
          headers: auth,
          data: { title: `Spike rework ${i}`, notes: null, assignedMembershipId: null, dueDate: null },
        })
      ).status(),
    ).toBe(201);
  }

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);
  const attention = page.locator('section', {
    has: page.getByRole('heading', { name: /Needs attention|نیازمند اقدام/ }),
  });
  await expect(attention.getByText(/Rework spike|جهش بازکاری/).first()).toBeVisible({ timeout: 15000 });
  // Spike items link straight to the real case.
  await attention.getByRole('link').first().click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases/${created.caseId}`), {
    timeout: 15000,
  });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('healthy lab shows the calm attention state', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `exc-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);
  const attention = page.locator('section', {
    has: page.getByRole('heading', { name: /Needs attention|نیازمند اقدام/ }),
  });
  await expect(attention.getByText(/Nothing needs action|موردی نیازمند/)).toBeVisible({
    timeout: 15000,
  });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('attention flags open revision requests with case deep links', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `excrev-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Review Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `RR${String(Date.now()).slice(-6)}`, name: 'Review Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `RR-${Date.now()}`, priority: 'Normal',
        dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  const png = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
    'base64',
  );
  const uploaded = (await (
    await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${created.caseId}`, {
      headers: auth,
      multipart: { file: { name: 'review.png', mimeType: 'image/png', buffer: png } },
    })
  ).json()) as { assetId: string };
  expect(
    (
      await request.post(`${API}/cases/${created.caseId}/revision-requests`, {
        headers: auth,
        data: { assetId: uploaded.assetId, body: 'Please re-check the margin' },
      })
    ).status(),
  ).toBe(201);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);
  const attention = page.locator('section', {
    has: page.getByRole('heading', { name: /Needs attention|نیازمند اقدام/ }),
  });
  await expect(attention.getByText(/Open revision requests|درخواست‌های بازبینی/).first()).toBeVisible({ timeout: 15000 });
  // The item links straight to the real case.
  await attention.getByRole('link').first().click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases/${created.caseId}`), {
    timeout: 15000,
  });
  expect(errors, 'console pageerrors').toEqual([]);
});
