// Regression coverage for two honest-navigation fixes:
// 1. Global search results are real links to the underlying records (cases,
//    customer accounts, members) instead of inert divs; the query is debounced
//    and mirrored into `?q=` so results are shareable and survive refresh.
// 2. `/org-structure/:unitId` honors the parameter: the unit is highlighted,
//    its roster is revealed, and an unknown id renders a not-found empty state
//    instead of silently showing the plain tree.
//
// Fixtures are seeded through the real API; assertions read the English
// dictionary copy the pages render.

import type { APIRequestContext, Page } from '@playwright/test';
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1';

interface LabSession {
  orgId: string;
  email: string;
  password: string;
  auth: { Authorization: string };
}

async function seedLab(request: APIRequestContext, tag: string): Promise<LabSession> {
  const seed = await seedOrg(request, tag);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email,
    password: seed.password,
    organizationId: seed.orgId,
  });
  const token = (await login.json()).tokens.accessToken as string;
  return {
    orgId: seed.orgId,
    email: seed.email,
    password: seed.password,
    auth: { Authorization: `Bearer ${token}` },
  };
}

async function apiJson<T>(
  request: APIRequestContext,
  session: LabSession,
  method: 'GET' | 'POST' | 'PATCH',
  url: string,
  data?: unknown,
): Promise<T> {
  const response = await request.fetch(`${API}${url}`, {
    method,
    headers: { ...session.auth, 'Content-Type': 'application/json' },
    data: data === undefined ? undefined : JSON.stringify(data),
  });
  if (!response.ok()) {
    throw new Error(`${method} ${url} → ${response.status()}: ${(await response.text()).slice(0, 400)}`);
  }
  const text = await response.text();
  return (text ? JSON.parse(text) : {}) as T;
}

/** Sign in through the real form, then land directly on an org-scoped route. */
async function openLabRoute(page: Page, session: LabSession, route: string): Promise<void> {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, session.email, session.password);
  await page.waitForURL(new RegExp(`/org/${session.orgId}`));
  await page.goto(`/org/${session.orgId}${route}`);
}

test.describe('search and org-structure deep links', () => {
  test('global search results navigate to the underlying records', async ({ page, request }) => {
    const session = await seedLab(request, `search-links-${Date.now()}`);
    const stamp = `E2E Clinic ${Date.now()}`;
    const clinic = await apiJson<{ clinicId: string }>(request, session, 'POST', `/orgs/${session.orgId}/clinics`, {
      name: stamp,
      contactName: null,
      email: null,
      phone: null,
      address: null,
      preferences: null,
      contactConsent: true,
      preferredChannel: null,
    });
    const item = await apiJson<{ itemId: string }>(request, session, 'POST', `/orgs/${session.orgId}/catalog/items`, {
      code: `E2E${String(Date.now()).slice(-6)}`,
      name: 'Zirconia Crown',
      category: 'Crown',
      unit: 'unit',
      basePrice: 120,
      currency: 'USD',
      description: null,
    });
    const created = await apiJson<{ caseId: string }>(request, session, 'POST', `/orgs/${session.orgId}/cases`, {
      clinicId: clinic.clinicId,
      dentistId: null,
      patientRef: `search-links-${Date.now()}`,
      priority: 'Normal',
      dueDate: null,
      notes: null,
      lines: [{
        catalogItemId: item.itemId,
        tooth: '11',
        shade: 'A2',
        material: 'Zirconia',
        quantity: 1,
        notes: null,
      }],
    });
    const detail = await apiJson<{ caseNumber: string }>(request, session, 'GET', `/cases/${created.caseId}`);

    // Case result: searching the exact case number yields a link to the case.
    await openLabRoute(page, session, `/search?q=${encodeURIComponent(detail.caseNumber)}`);
    const caseLink = page.locator(`a[href="/org/${session.orgId}/cases/${created.caseId}"]`);
    await expect(caseLink.getByText(detail.caseNumber, { exact: true })).toBeVisible();
    await caseLink.click();
    await expect(page).toHaveURL(new RegExp(`/org/${session.orgId}/cases/${created.caseId}$`));
    await expect(page.getByText(detail.caseNumber, { exact: true }).first()).toBeVisible();

    // Customer result: searching the exact clinic name yields a link to the
    // auto-provisioned customer account (CrmService creates one per clinic).
    const account = await apiJson<{ accountId: string }>(
      request, session, 'GET', `/clinics/${clinic.clinicId}/customer-account`,
    );
    await page.goto(`/org/${session.orgId}/search?q=${encodeURIComponent(stamp)}`);
    const accountLink = page.locator(`a[href="/org/${session.orgId}/customer-accounts/${account.accountId}"]`);
    await expect(accountLink).toBeVisible();
    await accountLink.click();
    await expect(page).toHaveURL(new RegExp(`/org/${session.orgId}/customer-accounts/${account.accountId}$`));
    await expect(page.getByText(stamp, { exact: true }).first()).toBeVisible();
  });

  test('org-structure unit route highlights the unit and its roster', async ({ page, request }) => {
    const session = await seedLab(request, `search-org-${Date.now()}`);
    const stamp = Date.now();
    const parent = await apiJson<{ orgUnitId: string }>(request, session, 'POST', `/orgs/${session.orgId}/org-units`, {
      name: `E2E DeepLink ${stamp}`,
      kind: 'Team',
      description: null,
      sortOrder: 0,
      isActive: true,
    });

    await openLabRoute(page, session, `/org-structure/${parent.orgUnitId}`);
    await expect(page.getByRole('heading', { level: 1, name: 'Organization Structure', exact: true })).toBeVisible();
    const card = page.locator(`#unit-${parent.orgUnitId}`);
    await expect(card).toBeVisible();
    await expect(card.getByText(`E2E DeepLink ${stamp}`, { exact: true })).toBeVisible();
    // The deep-linked unit reveals its roster section. The row's own summary
    // already shows "0 members"; the revealed roster adds a second one, so an
    // exact count proves the section mounted rather than just the summary.
    await expect(card.getByText('Members', { exact: true })).toBeVisible();
    await expect(card.getByText('0 members', { exact: true })).toHaveCount(2);

    // Unknown ids render a not-found empty state, not a silent plain tree.
    await page.goto(`/org/${session.orgId}/org-structure/00000000-0000-0000-0000-000000000000`);
    await expect(page.getByText('The requested item was not found.', { exact: true })).toBeVisible();

    // Nested units resolve as well: the child row highlights and reveals its roster.
    const child = await apiJson<{ orgUnitId: string }>(request, session, 'POST', `/orgs/${session.orgId}/org-units`, {
      name: `E2E DeepLink Child ${stamp}`,
      kind: 'Department',
      parentId: parent.orgUnitId,
      description: null,
      sortOrder: 0,
      isActive: true,
    });
    await page.goto(`/org/${session.orgId}/org-structure/${child.orgUnitId}`);
    const childRow = page.locator(`#unit-${child.orgUnitId}`);
    await expect(childRow).toBeVisible();
    await expect(childRow.getByText(`E2E DeepLink Child ${stamp}`, { exact: true })).toBeVisible();
    await expect(childRow.getByText('Members', { exact: true })).toBeVisible();
    await expect(childRow.locator('div.mt-2').getByText('0 members', { exact: true })).toBeVisible();
  });
});
