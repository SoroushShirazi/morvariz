// Batch89 mocked: clinic detail contacts, notes, timeline, commercial.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

let contacts: { contactId: string; fullName: string; category: string; email?: string | null; phone?: string | null; isActive: boolean }[] = [];
let notes: { noteId: string; category: string; body: string; createdAtUtc: string }[] = [];

async function mockCustomer(page: import('@playwright/test').Page) {
  contacts = [{ contactId: 'c-1', fullName: 'Mina Finance', category: 'Finance', email: null, phone: null, isActive: true }];
  notes = [{ noteId: 'n-1', category: 'Relationship', body: 'Prefers morning calls', createdAtUtc: '2026-11-05T10:00:00Z' }];
  await page.route('**/api/v1/clinics/cl-1', (route) => route.fulfill({
    json: { clinicId: 'cl-1', name: 'Mock Clinic', contactName: 'Liaison', email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null, isActive: true, dentistCount: 1 },
  }));
  await page.route('**/api/v1/clinics/cl-1/dentists*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/clinics/cl-1/price-overrides', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/catalog/items*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/v1/clinics/cl-1/intelligence', (route) => route.fulfill({
    json: { clinicId: 'cl-1', clinicName: 'Mock Clinic', asOfUtc: '2026-11-05T10:00:00Z', cases: { total: 0, open: 0, completed: 0, cancelledOrRejected: 0, overdueOpen: 0 }, feedback: { count: 0, averageScore: null, unhappyCount: 0 }, recentCases: [], recentFeedback: [], warnings: [], truncated: false },
  }));
  await page.route('**/api/v1/clinics/cl-1/onboarding', (route) => route.fulfill({
    json: { clinicId: 'cl-1', clinicName: 'Mock Clinic', complete: false, completedCount: 0, requiredCount: 5, steps: [], asOfUtc: '2026-11-05T10:00:00Z' },
  }));
  await page.route('**/api/v1/orgs/*/clinics/*/statement', (route) => route.fulfill({
    json: { clinicId: 'cl-1', clinicName: 'Mock Clinic', asOfUtc: '2026-11-05T10:00:00Z', lines: [], totals: [], truncated: false },
  }));
  await page.route('**/api/v1/clinics/cl-1/contacts*', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as { fullName: string; category: string } | null;
      const row = { contactId: 'c-9', fullName: body?.fullName ?? 'New', category: body?.category ?? 'General', email: null, phone: null, isActive: true };
      contacts.push(row);
      await route.fulfill({ json: row, status: 201 });
      return;
    }
    await route.fulfill({ json: contacts });
  });
  await page.route('**/api/v1/clinics/contacts/*/status', async (route) => {
    const id = route.request().url().split('/contacts/')[1].split('/')[0];
    const row = contacts.find((c) => c.contactId === id);
    if (row) row.isActive = false;
    await route.fulfill({ json: row ?? {} });
  });
  await page.route('**/api/v1/clinics/cl-1/notes', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as { body: string; category: string } | null;
      const row = { noteId: 'n-9', category: body?.category ?? 'General', body: body?.body ?? '', createdAtUtc: '2026-11-05T10:00:00Z' };
      notes.push(row);
      await route.fulfill({ json: row, status: 201 });
      return;
    }
    await route.fulfill({ json: notes });
  });
  await page.route('**/api/v1/clinics/cl-1/timeline', (route) => route.fulfill({
    json: { events: [{ kind: 'clinic', label: 'Clinic record', detail: 'Mock Clinic', at: '2026-11-05T10:00:00Z', source: 'crm.Clinics' }], truncated: false },
  }));
  await page.route('**/api/v1/clinics/cl-1/commercial', (route) => route.fulfill({
    json: { agreements: [], priceLists: [], overrides: [], note: 'Agreements are references only.' },
  }));
}

test.describe('batch89 customer platform (mocked API)', () => {
  test('contacts deactivate and notes stay internal', async ({ page, request }) => {
    const org = await seedOrg(request, 'b89c');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockCustomer(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/clinics/cl-1`);
    await expect(page.getByText('Authorized contacts').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('Mina Finance').first()).toBeVisible();
    const row = page.locator('li', { hasText: 'Mina Finance' }).first();
    await row.getByRole('button', { name: 'Deactivate' }).click();
    await expect(row.getByRole('button', { name: 'Reactivate' })).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('Internal notes').first()).toBeVisible();
    await expect(page.getByText('Prefers morning calls').first()).toBeVisible();
  });

  test('timeline shows source events and commercial note', async ({ page, request }) => {
    const org = await seedOrg(request, 'b89t');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockCustomer(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/clinics/cl-1`);
    await expect(page.getByText('Relationship timeline').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('crm.Clinics').first()).toBeVisible();
    await expect(page.getByText('Agreements are references only.').first()).toBeVisible();
  });
});
