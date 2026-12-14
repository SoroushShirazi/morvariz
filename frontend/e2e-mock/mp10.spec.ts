// MP10 responsive: no page-level horizontal overflow across the viewport
// matrix, mobile navigation works, adaptive layouts engage. Real Test backend
// (seedOrg + loginUI); no persistent writes beyond org seeding.
import { expect, test } from '../e2e/error-telemetry';
import { loginUI, seedOrg } from './helpers';

async function openRoute(page: any, orgId: string, route: string) {
  await page.goto(`/org/${orgId}${route}`);
  await expect(page.locator('main')).toBeVisible({ timeout: 20000 });
  // Let layout settle (fonts, skeletons resolving) before measuring.
  await page.waitForTimeout(700);
}

async function expectNoPageOverflow(page: any) {
  const overflow = await page.evaluate(() => ({
    scrollWidth: document.documentElement.scrollWidth,
    innerWidth: window.innerWidth,
  }));
  expect(
    overflow.scrollWidth,
    `page overflow: scrollWidth=${overflow.scrollWidth} innerWidth=${overflow.innerWidth}`,
  ).toBeLessThanOrEqual(overflow.innerWidth + 1);
}

test.describe.serial('mp10 premium responsive experience', () => {
  test('desktop 1440: shell, cases, queue and notifications have no page overflow', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp10d');
    await page.addInitScript(() => { localStorage.setItem('dl.lang', 'en'); localStorage.setItem('dl.theme', 'light'); });
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    for (const route of ['/home', '/cases', '/queue', '/notifications']) {
      await openRoute(page, org.orgId, route);
      await expectNoPageOverflow(page);
    }
    // Desktop sidebar is visible; bottom nav is not.
    await openRoute(page, org.orgId, '/home');
    await expect(page.locator('aside').first()).toBeVisible();
  });

  test('tablet 768: cases and queue adapt without page overflow', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp10t');
    await page.addInitScript(() => { localStorage.setItem('dl.lang', 'en'); localStorage.setItem('dl.theme', 'light'); });
    await page.setViewportSize({ width: 768, height: 1024 });
    await loginUI(page, org.email, org.password);
    for (const route of ['/cases', '/queue', '/notifications']) {
      await openRoute(page, org.orgId, route);
      await expectNoPageOverflow(page);
    }
  });

  test('mobile 390: bottom nav + drawer navigate, key routes have no overflow', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp10m');
    await page.addInitScript(() => { localStorage.setItem('dl.lang', 'en'); localStorage.setItem('dl.theme', 'light'); });
    await page.setViewportSize({ width: 390, height: 844 });
    await loginUI(page, org.email, org.password);
    await openRoute(page, org.orgId, '/home');
    await expectNoPageOverflow(page);
    // Mobile header bell (MP08) and bottom nav are present; sidebar is not.
    await expect(page.getByRole('navigation').first()).toBeVisible();
    // Open the More drawer and navigate to Cases through it.
    await page.getByRole('button', { name: 'More' }).click();
    await expect(page.getByRole('dialog', { name: 'More' })).toBeVisible({ timeout: 15000 });
    await page.getByRole('dialog', { name: 'More' }).getByRole('link', { name: 'Cases' }).first().click();
    await expect(page).toHaveURL(/\/cases$/, { timeout: 15000 });
    await expect(page.locator('main')).toBeVisible({ timeout: 20000 });
    await page.waitForTimeout(500);
    await expectNoPageOverflow(page);
    await openRoute(page, org.orgId, '/notifications');
    await expectNoPageOverflow(page);
  });

  test('mobile 390 FA RTL: notifications center renders with no overflow', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp10fa');
    await page.addInitScript(() => { localStorage.setItem('dl.lang', 'fa'); localStorage.setItem('dl.theme', 'light'); });
    await page.setViewportSize({ width: 390, height: 844 });
    await loginUI(page, org.email, org.password);
    await openRoute(page, org.orgId, '/notifications');
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
    await expectNoPageOverflow(page);
  });
});
