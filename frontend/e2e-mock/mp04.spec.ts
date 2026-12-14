// MP04 mocked: dashboard personalization — customize, hide, reorder,
// save persists across reload, reset restores role default.
import { expect, test } from '../e2e/error-telemetry';
import { loginUI, seedOrg } from './helpers';

test.describe('mp04 personalized dashboard (mocked API + real Test backend)', () => {
  test('customize hides a widget, persists reload, resets to default', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp04d');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/home`);
    await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
    const dash = page.locator('[data-widget="deliveries"]');
    await expect(dash).toBeVisible({ timeout: 20000 });
    await page.getByRole('button', { name: 'Customize dashboard' }).click();
    await expect(page.getByText('Widget library', { exact: true })).toBeVisible({ timeout: 15000 });
    // Hide Upcoming deliveries via its × remove button.
    await page.getByRole('button', { name: /Remove: Upcoming deliveries/ }).click();
    await expect(page.locator('[data-widget="deliveries"]')).toHaveCount(0);
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(page.getByText('Dashboard layout saved.')).toBeVisible({ timeout: 15000 });
    await expect(page.locator('[data-widget="deliveries"]')).toHaveCount(0);
    await page.reload();
    await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
    await expect(page.locator('[data-widget="deliveries"]')).toHaveCount(0);
    // Reset restores the role default (deliveries back).
    await page.getByRole('button', { name: 'Customize dashboard' }).click();
    await page.getByRole('button', { name: 'Reset to role default' }).click();
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(page.locator('[data-widget="deliveries"]')).toBeVisible({ timeout: 20000 });
  });

  test('reorder moves a widget above its neighbor', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp04r');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/home`);
    await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
    await expect(page.locator('[data-widget="blocked"]')).toBeVisible({ timeout: 20000 });
    const before = await page.locator('div[data-widget]').evaluateAll((els) =>
      els.map((e) => e.getAttribute('data-widget')),
    );
    expect(before.indexOf('blocked')).toBeGreaterThan(-1);
    await page.getByRole('button', { name: 'Customize dashboard' }).click();
    await page.getByRole('button', { name: /Move up: Blocked/ }).click();
    await page.getByRole('button', { name: /Move up: Blocked/ }).click();
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(page.getByText('Dashboard layout saved.')).toBeVisible({ timeout: 15000 });
    const after = await page.locator('div[data-widget]').evaluateAll((els) =>
      els.map((e) => e.getAttribute('data-widget')),
    );
    expect(after.indexOf('blocked')).toBeLessThan(before.indexOf('blocked'));
  });
});
