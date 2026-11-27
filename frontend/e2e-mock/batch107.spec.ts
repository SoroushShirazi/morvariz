// Batch107 mocked: grouped navigation — groups render, collapse works,
// nav search filters, pins persist, drawer docks at inline-start.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

test.describe('batch107 navigation (mocked API)', () => {
  test('groups render, collapse hides links, active group stays', async ({ page, request }) => {
    const org = await seedOrg(request, 'b107n');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/members`);
    const sidebar = page.locator('asidenav, aside').first();
    await expect(page.getByText('Workspace', { exact: true }).first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('Dental cases', { exact: true }).first()).toBeVisible();
    await page.getByRole('button', { name: /Collapse group: Dental cases/ }).click();
    await expect(page.getByRole('link', { name: 'Cases', exact: true })).toHaveCount(0);
    await expect(page.getByRole('link', { name: 'Members', exact: true }).first()).toBeVisible();
    await page.getByRole('button', { name: /Expand group: Dental cases/ }).click();
    await expect(page.getByRole('link', { name: 'Cases', exact: true }).first()).toBeVisible();
  });

  test('nav search filters modules and pins persist', async ({ page, request }) => {
    const org = await seedOrg(request, 'b107s');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/home`);
    await page.getByPlaceholder('Search modules…').fill('case');
    await expect(page.getByRole('link', { name: /Cases/ }).first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByRole('link', { name: 'Production', exact: true })).toHaveCount(0);
    await page.keyboard.press('Escape');
    await page.getByRole('link', { name: 'Members', exact: true }).first().hover();
    await page.getByRole('button', { name: /Pin module: Members/ }).click();
    await expect(page.getByText('Pinned', { exact: true }).first()).toBeVisible();
    await page.reload();
    await expect(page.getByText('Pinned', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  });

  test('drawer docks at inline-start side', async ({ page, request }) => {
    const org = await seedOrg(request, 'b107d');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 390, height: 844 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/home`);
    await page.getByRole('button', { name: 'More' }).click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toBeVisible({ timeout: 15000 });
    // Drawer slides in over ~280ms; measure after it settles to avoid
    // mid-animation transforms (flaky x mid-flight).
    await page.waitForTimeout(500);
    const box = await dialog.boundingBox();
    expect(box).not.toBeNull();
    expect(Math.abs((box?.x ?? 999))).toBeLessThan(8);
  });

  test('active link carries aria-current', async ({ page, request }) => {
    const org = await seedOrg(request, 'b107a');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/members`);
    const active = page.locator('aside a.sidebar-link.is-active').first();
    await expect(active).toBeVisible({ timeout: 15000 });
    await expect(active).toHaveAttribute('aria-current', 'page');
  });
});
