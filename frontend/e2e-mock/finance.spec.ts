// Batch70 frontend interaction verification (mocked API, isolated from prod data).
// Command center counts + drill-down, ledger detail/CSV, aging buckets, RTL.
// Auth + org are real (isolated Test API); everything else comes from the mocks.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const ROSTER = [
  { membershipId: 'm-1', userName: 'Dana' },
  { membershipId: 'm-2', userName: 'Omar' },
];

const FORECAST = {
  from: '2026-10-01',
  to: '2026-10-31',
  clinicId: null,
  clinicName: null,
  asOfUtc: '2026-10-15T10:00:00Z',
  totals: [
    { currency: 'USD', collectedInPeriod: 50, overdueOutstanding: 370, expectedInPeriod: 200, undatedOutstanding: 120, outstandingTotal: 690 },
  ],
  buckets: [
    {
      weekStarting: '2026-10-20',
      currency: 'USD',
      expected: 200,
      lines: [
        { invoiceId: 'inv-future', invoiceNumber: 'INV-2026-0003', clinicId: 'c-1', clinicName: 'Bright', dueDate: '2026-10-25', balance: 200, status: 'Issued' },
      ],
    },
  ],
  overdue: [
    { invoiceId: 'inv-10', invoiceNumber: 'INV-2026-0001', clinicId: 'c-1', clinicName: 'Bright', dueDate: '2026-10-05', balance: 100, status: 'PartiallyPaid' },
    { invoiceId: 'inv-45', invoiceNumber: 'INV-2026-0002', clinicId: 'c-1', clinicName: 'Bright', dueDate: '2026-08-31', balance: 270, status: 'Issued' },
  ],
  truncated: false,
};

function row(id: string, num: string, status: string, balance: number, extra: Record<string, unknown> = {}) {
  return {
    invoiceId: id,
    invoiceNumber: num,
    caseId: 'case-9',
    caseNumber: 'C-9',
    clinicId: 'c-1',
    clinicName: 'Bright',
    currency: 'USD',
    total: 150,
    paidAmount: 150 - balance,
    balance,
    status,
    createdAtUtc: '2026-10-01T10:00:00Z',
    ...extra,
  };
}

const DETAIL = {
  invoiceId: 'inv-10',
  invoiceNumber: 'INV-2026-0001',
  caseId: 'case-9',
  caseNumber: 'C-9',
  clinicId: 'c-1',
  clinicName: 'Bright',
  currency: 'USD',
  subtotal: 150,
  discountAmount: 0,
  total: 150,
  paidAmount: 50,
  balance: 100,
  status: 'PartiallyPaid',
  issuedAtUtc: '2026-09-01T10:00:00Z',
  dueDate: '2026-10-05',
  cancelReason: null,
  lines: [{ invoiceLineId: 'l-1', caseLineId: null, description: 'Zirconia Crown', quantity: 1, unitPrice: 150, lineTotal: 150 }],
  payments: [{ paymentId: 'p-1', amount: 50, currency: 'USD', method: 'transfer', reference: 'REF-1', createdByMembershipId: 'm-2', createdAtUtc: '2026-09-05T10:00:00Z' }],
  createdAtUtc: '2026-09-01T10:00:00Z',
};

const PNG = Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a]);

test.describe('finance command center (mocked API)', () => {
  test('overview counts link into the filtered ledger', async ({ page, request }) => {
    const org = await seedOrg(request, 'finmock');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/invoices*', async (route) => {
      const url = new URL(route.request().url());
      if (url.searchParams.get('pageSize') === '1') {
        const status = url.searchParams.get('status');
        const counts: Record<string, number> = { Draft: 1, Issued: 2, PartiallyPaid: 1, Paid: 5, Cancelled: 0 };
        await route.fulfill({ json: { items: [], total: counts[status ?? ''] ?? 0 } });
        return;
      }
      const status = url.searchParams.get('status');
      const all = [row('i-1', 'INV-1', 'Issued', 150), row('i-2', 'INV-2', 'Issued', 80)];
      const items = status ? all.filter((r) => r.status === status) : all;
      await route.fulfill({ json: { items, total: items.length } });
    });
    await page.route('**/api/v1/orgs/*/finance/forecast*', (route) => route.fulfill({ json: FORECAST }));
    await page.route('**/api/v1/orgs/*/clinics*', (route) =>
      route.fulfill({ json: { items: [{ clinicId: 'c-1', name: 'Bright' }], total: 1 } }),
    );
    await page.route('**/api/v1/invoices/*/pdf', (route) =>
      route.fulfill({ body: PNG, contentType: 'application/pdf' }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/finance`);

    await expect(page.getByRole('heading', { name: 'Financial overview' })).toBeVisible();
    await page.getByRole('button', { name: 'View details: Issued' }).click();
    await expect(page.getByText('INV-1').first()).toBeVisible();
    await expect(page.getByText('1 / 1', { exact: true })).toBeVisible();
  });

  test('ledger detail shows lines, payments, and exports CSV', async ({ page, request }) => {
    const org = await seedOrg(request, 'finmockd');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    const items = [row('inv-10', 'INV-2026-0001', 'PartiallyPaid', 100)];
    await page.route('**/api/v1/orgs/*/invoices*', async (route) => {
      const url = new URL(route.request().url());
      if (url.searchParams.get('pageSize') === '1') {
        await route.fulfill({ json: { items: [], total: items.length } });
        return;
      }
      await route.fulfill({ json: { items, total: items.length } });
    });
    await page.route('**/api/v1/orgs/*/finance/forecast*', (route) => route.fulfill({ json: FORECAST }));
    await page.route('**/api/v1/orgs/*/clinics*', (route) =>
      route.fulfill({ json: { items: [{ clinicId: 'c-1', name: 'Bright' }], total: 1 } }),
    );
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/invoices/*/pdf', (route) =>
      route.fulfill({ body: PNG, contentType: 'application/pdf' }),
    );
    await page.route('**/api/v1/invoices/inv-10', (route) => route.fulfill({ json: DETAIL }));
    await page.route('**/api/v1/cases/case-9', (route) =>
      route.fulfill({ json: { caseId: 'case-9', caseNumber: 'C-9', status: 'Accepted' } }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/finance`);

    await page.getByRole('button', { name: 'View details: INV-2026-0001' }).click();
    await expect(page.getByText('Invoice lines (1)')).toBeVisible();
    await expect(page.getByText('Zirconia Crown × 1')).toBeVisible();
    await expect(page.getByText('Payment history (1)')).toBeVisible();
    await expect(page.getByText('REF-1', { exact: false })).toBeVisible();
    await expect(page.getByText('Omar')).toBeVisible();

    const download = page.waitForEvent('download');
    await page.getByRole('button', { name: 'Export ledger (CSV)' }).click();
    expect((await download).suggestedFilename()).toMatch(/\.csv$/);
  });

  test('aging buckets derive from real due dates without cross-currency sums', async ({ page, request }) => {
    const org = await seedOrg(request, 'finmocka');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/invoices*', async (route) => {
      const url = new URL(route.request().url());
      if (url.searchParams.get('pageSize') === '1') {
        await route.fulfill({ json: { items: [], total: 0 } });
        return;
      }
      await route.fulfill({ json: { items: [], total: 0 } });
    });
    await page.route('**/api/v1/orgs/*/finance/forecast*', (route) => route.fulfill({ json: FORECAST }));
    await page.route('**/api/v1/orgs/*/clinics*', (route) =>
      route.fulfill({ json: { items: [], total: 0 } }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/finance`);

    await expect(page.getByRole('heading', { name: 'Receivables aging' })).toBeVisible();
    await expect(page.getByText('No due date', { exact: true })).toBeVisible();
    await expect(page.getByText('120 USD', { exact: true })).toBeVisible();
  });

  test('RTL locale and empty states', async ({ page, request }) => {
    const org = await seedOrg(request, 'finmocke');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
    await page.route('**/api/v1/orgs/*/invoices*', (route) =>
      route.fulfill({ json: { items: [], total: 0 } }),
    );
    await page.route('**/api/v1/orgs/*/finance/forecast*', (route) =>
      route.fulfill({
        json: { ...FORECAST, totals: [], buckets: [], overdue: [] },
      }),
    );
    await page.route('**/api/v1/orgs/*/clinics*', (route) =>
      route.fulfill({ json: { items: [], total: 0 } }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/finance`);
    await expect(page.locator('html[dir="rtl"]')).toBeAttached();
    await expect(page.getByRole('heading', { name: 'نمای کلی مالی' })).toBeVisible();
  });
});
