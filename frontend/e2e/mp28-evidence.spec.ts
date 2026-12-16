// Phase 28 evidence: real browser journey for the governed automation builder.
// Fixtures are synthetic organizations only; no external provider is used.

import { expect, test } from './error-telemetry';
import { mkdirSync } from 'node:fs';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/automation-builder';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(720, 520);
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/${file}` });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Automation evidence is captured on desktop with mobile/RTL passes.');
test.setTimeout(900_000);

test('mp28 evidence: deterministic draft, visual designer, simulation, governance and execution', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const tag = `${Date.now()}`;
  const seed = await seedOrg(request, `mp28-${tag}`);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId,
  });
  expect(await login.json()).toBeTruthy();

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));

  await page.goto(`/org/${seed.orgId}/automations`);
  await expect(page.getByRole('heading', { level: 1, name: 'Automations' })).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('No automation has been created yet.')).toBeVisible();
  await shot(page, 'auto-overview-en.png');

  await page.getByLabel('What should be automated?').fill(
    'When a new case is created, notify the production lead');
  await page.getByRole('button', { name: 'Generate draft' }).click();
  await expect(page).toHaveURL(/\/automations\/[0-9a-f-]+$/, { timeout: 30000 });
  await expect(page.getByText('Automation builder')).toBeVisible();
  await shot(page, 'auto-ai-draft-en.png');

  await page.getByRole('button', { name: /Send in-app notification/ }).click();
  await page.getByLabel('Recipient').selectOption({ index: 1 });
  await page.getByLabel('Event type').selectOption('review-requested');
  await page.getByLabel('Notification category').selectOption('production');
  await page.getByRole('button', { name: 'Save draft' }).click();
  await expect(page.getByText('Saved', { exact: true })).toBeVisible({ timeout: 20000 });

  await page.getByRole('button', { name: 'Validate' }).click();
  await expect(page.getByText('Graph is valid')).toBeVisible({ timeout: 20000 });
  await page.getByRole('button', { name: 'Simulate' }).click();
  await expect(page.getByText('Simulation result')).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('no real side effects')).toBeVisible();
  await page.getByText('Validation and simulation').scrollIntoViewIfNeeded();
  await shot(page, 'auto-simulation-en.png');

  await page.getByRole('button', { name: 'Submit for review' }).click();
  await expect(page.getByText('InReview').first()).toBeVisible({ timeout: 20000 });
  await page.getByRole('button', { name: 'Approve' }).click();
  await expect(page.getByText('Approved').first()).toBeVisible({ timeout: 20000 });
  await page.getByRole('button', { name: 'Publish' }).click();
  await expect(page.getByText('Published').first()).toBeVisible({ timeout: 20000 });
  await page.getByRole('button', { name: 'Enable' }).click();
  await expect(page.getByText('Enabled').first()).toBeVisible({ timeout: 20000 });
  await shot(page, 'auto-designer-en.png');

  await page.getByRole('button', { name: 'Run manually' }).click();
  await expect(page.getByText('Succeeded').first()).toBeVisible({ timeout: 30000 });
  await page.getByRole('button', { name: /Case created.*manual|Case created.*Succeeded/i }).first().click();
  await expect(page.getByText('Execution detail')).toBeVisible({ timeout: 20000 });
  await page.getByRole('heading', { name: 'Executions' }).scrollIntoViewIfNeeded();
  await shot(page, 'auto-execution-en.png');

  await page.goto(`/org/${seed.orgId}/automations`);
  const templateHeading = page.getByRole('heading', { name: 'Start from a template' });
  await expect(templateHeading).toBeVisible({ timeout: 20000 });
  await page.getByRole('button', { name: 'Use template' }).first().scrollIntoViewIfNeeded();
  await shot(page, 'auto-templates-en.png');
  await page.getByRole('button', { name: 'Use template' }).first().click();
  await expect(page).toHaveURL(/\/automations\/[0-9a-f-]+$/, { timeout: 30000 });
  await expect(page.getByText('Automation builder')).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Case created').first()).toBeVisible({ timeout: 20000 });
  await shot(page, 'auto-template-use-en.png');

  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seed.orgId}/automations`);
  await expect(page.getByRole('heading', { level: 1, name: 'Automations' })).toBeVisible({ timeout: 20000 });
  await shot(page, 'auto-mobile-en.png');

  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto(`/org/${seed.orgId}/automations`);
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: 'اتوماسیون‌ها' }))
    .toBeVisible({ timeout: 20000 });
  await shot(page, 'auto-rtl-fa.png');
});
