// Accessibility regression (axe-core): no serious or critical violations on
// the public login page and the core authenticated workspace (en + fa).
import AxeBuilder from '@axe-core/playwright';
import { expect, test } from './error-telemetry';
import { loginUI, seedOrg } from './helpers';

async function noSeriousViolations(page: import('@playwright/test').Page, scope: string) {
  const results = await new AxeBuilder({ page })
    .withTags(['wcag2a', 'wcag2aa'])
    .analyze();
  const blocking = results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical');
  expect(
    blocking.map((v) => `${v.id}(${v.impact}):\n` + v.nodes.map((n) => `  - ${JSON.stringify(n.target)} :: ${(n.html ?? '').slice(0, 160)}`).join('\n')).join('\n'),
    `${scope} serious/critical axe violations`,
  ).toEqual('');
}

/** Wait for finite entrance animations to finish before measuring contrast.
 *  axe folds ancestor opacity into the effective colors, so auditing a sheet
 *  that is still fading in reports false color-contrast failures. Infinite
 *  ambient motion (the decorative stage float) is intentionally excluded. */
async function settleEntrance(page: import('@playwright/test').Page) {
  await page
    .waitForFunction(
      () =>
        document.getAnimations().every((animation) => {
          if (animation.playState !== 'running') return true;
          const timing = (animation.effect as KeyframeEffect | null)?.getTiming();
          return timing?.iterations === Infinity;
        }),
      null,
      { timeout: 5000 },
    )
    .catch(() => {});
}

test('login page has no serious accessibility violations', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await page.goto('/login');
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  await settleEntrance(page);
  await noSeriousViolations(page, 'login');
});

test('core workspace has no serious violations (en + fa)', async ({ page, request }) => {
  test.setTimeout(240000);
  for (const lang of ['en', 'fa'] as const) {
    await page.addInitScript((l) => localStorage.setItem('dl.lang', l), lang);
    const seed = await seedOrg(request, `a11y-${lang}-${Date.now()}`);
    const errors: string[] = [];
    page.on('pageerror', (e) => errors.push(String(e)));
    await loginUI(page, seed.email, seed.password);
    for (const theme of ['light', 'dark'] as const) {
      if (theme === 'dark') {
        await page.goto(`/org/${seed.orgId}`);
        await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({ timeout: 15000 });
        const wide = (page.viewportSize()?.width ?? 1280) >= 768;
        if (!wide) {
          // Mobile has no topbar controls: theme lives in the drawer sheet.
          await page.getByRole('button', { name: /More|بیشتر/ }).click();
          await expect(page.getByRole('dialog')).toBeVisible({ timeout: 10000 });
        }
        await page.getByRole('button', { name: lang === 'fa' ? 'ظاهر' : 'Appearance' }).click();
        await page.getByRole('tab', { name: lang === 'fa' ? 'تیره (استودیو دقیق)' : /Dark/ }).click();
        await expect(page.locator('html[data-theme="dark"]')).toBeAttached();
      }
      for (const route of ['', '/cases', '/queue', '/production'] as const) {
        await page.goto(`/org/${seed.orgId}${route}`);
        await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({ timeout: 15000 });
        await page.waitForTimeout(600);
        await settleEntrance(page);
        await noSeriousViolations(page, `${lang} ${theme} ${route || '/'}`);
      }
    }
    expect(errors, 'console pageerrors').toEqual([]);
    await page.context().clearCookies();
    await page.evaluate(() => localStorage.clear());
  }
});
