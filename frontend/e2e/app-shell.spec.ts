// App-shell stability: sidebar geometry, fonts, navigation calm.
// Regression cover for the reported sidebar jitter + Persian typography work.

import { expect, test } from './error-telemetry';
import { seedOrg } from './helpers';

async function loginUI(page: import('@playwright/test').Page, email: string, password: string) {
  await page.goto('/login');
  await page.getByLabel(/^(نام کاربری یا ایمیل|Username or email)$/i).fill(email);
  await page.getByLabel(/^(گذرواژه|Password)$/i).fill(password);
  await page.getByRole('button', { name: /ورود|Sign in/ }).click();
  await page.waitForURL(/\/(orgs\/new|gate|org\/)/);
}

test('sidebar items do not move on hover and survive main scroll', async ({ page, request }) => {
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'en');
    localStorage.setItem('dl.theme', 'light');
  });
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `shell-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto(`/org/${seed.orgId}/release`);
  await expect(page.getByRole('heading', { name: /Release and support/ })).toBeVisible({ timeout: 20000 });

  const tops = () =>
    page.evaluate(() =>
      Array.from(document.querySelectorAll('aside a.sidebar-link')).map((a) => (a as HTMLElement).offsetTop));
  const before = await tops();
  // Pinned to the audited nav size (49 dests in layout.tsx NAV_GROUPS, incl.
  // Production, Control Tower and Subscription): catches accidental
  // additions/removals; geometry assertions below are the point. Batch107
  // re-architected the sidebar into 8 workflow groups exposing every permitted
  // route; later phases added Automations and the Production Control Tower.
  // See docs/engineering/batch-107/.
  expect(before.length).toBe(49);
  // Hover without scroll-into-view: neighbors must keep their layout position.
  const target = page.locator('aside a.sidebar-link').nth(6);
  const box = await target.boundingBox();
  if (box) {
    await page.mouse.move(box.x + box.width - 24, box.y + box.height / 2);
    await page.waitForTimeout(350);
  }
  const afterHover = await tops();
  for (let i = 0; i < before.length; i++) {
    expect(Math.abs(afterHover[i] - before[i]), `nav item ${i} moved on hover`).toBeLessThanOrEqual(0.5);
  }
  // Main scroll must not relocate sidebar items (sticky shell contract).
  await page.evaluate(() => window.scrollTo(0, 900));
  await page.waitForTimeout(400);
  const afterScroll = await tops();
  for (let i = 0; i < before.length; i++) {
    expect(Math.abs(afterScroll[i] - before[i]), `nav item ${i} moved on main scroll`).toBeLessThanOrEqual(0.5);
  }
  // Route change moves the active marker without remounting the nav list.
  const listBefore = await page.evaluate(() => document.querySelectorAll('aside a.sidebar-link').length);
  await page.locator('aside a.sidebar-link', { hasText: 'Members' }).click();
  await expect(page).toHaveURL(/\/members$/);
  const listAfter = await page.evaluate(() => document.querySelectorAll('aside a.sidebar-link').length);
  expect(listAfter).toBe(listBefore);
  await expect(page.locator('aside a.sidebar-link.is-active')).toContainText('Members');
  expect(errors, 'console pageerrors').toEqual([]);
});

test('sidebar links keep pixel geometry while hovered', async ({ page, request }) => {
  // Phase 70 P0: a 1px hover translateX twitched every non-active link on
  // pointer enter/leave. The Phase 63 gate measured offsetTop (layout only),
  // so it stayed green. This pins the painted box instead: reintroducing any
  // hover shift fails here. Covers LTR + RTL (mirrored nudge).
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'en');
    localStorage.setItem('dl.theme', 'light');
  });
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `shellhover-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.setViewportSize({ width: 1440, height: 900 });
  for (const lang of ['en', 'fa'] as const) {
    await page.evaluate((l) => localStorage.setItem('dl.lang', l), lang);
    await page.goto(`/org/${seed.orgId}/release`);
    await expect(page.getByRole('heading', { name: /Release and support|انتشار و پشتیبانی/ })).toBeVisible({ timeout: 20000 });
    await page.waitForTimeout(600);
    for (const n of [2, 6, 12]) {
      const link = page.locator('aside a.sidebar-link').nth(n);
      // Batch107: the audited nav is taller (39 links in 8 groups), so deep
      // links may start below the fold. Settle scrolling FIRST, then pin the
      // painted box — any delta after that is a genuine hover twitch, not a
      // scroll-into-view artifact.
      await link.scrollIntoViewIfNeeded();
      await page.waitForTimeout(250);
      const before = await link.boundingBox();
      // Manual mouse placement: Playwright's hover() re-scrolls on its own,
      // which would move the box inside the scrollable aside and fake a
      // failure. mouse.move never scrolls, so any delta is a real twitch.
      if (before) {
        await page.mouse.move(before.x + before.width / 2, before.y + before.height / 2);
        await page.waitForTimeout(250);
      }
      const during = await link.boundingBox();
      expect(before && during ? Math.abs(during.x - before.x) : 99, `${lang} link ${n} shifted on hover`).toBeLessThanOrEqual(0.5);
      expect(before && during ? Math.abs(during.y - before.y) : 99, `${lang} link ${n} shifted on hover`).toBeLessThanOrEqual(0.5);
    }
  }
  expect(errors, 'console pageerrors').toEqual([]);
});

test('unknown nested route funnels safely to the org home', async ({ page, request }) => {
  // BUG-103 follow-up (verified by navigation trace): an unmatched section
  // slug never renders the workspace — the top-level catch-all funnels it to
  // /gate, which returns it to the org home. So no section can ever be
  // mislabeled; pin the safe landing (genuine Home context, no dead page).
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'en');
    localStorage.setItem('dl.theme', 'light');
  });
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `shellcrumb-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto(`/org/${seed.orgId}/no-such-section-xyz`);
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}$`), { timeout: 15000 });
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  await expect(page.locator('div.sticky.top-0 p').first()).toHaveText('Home');
  expect(errors, 'console pageerrors').toEqual([]);
});

test('unknown org id shows an access wall, never the workspace', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `shellwall-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  // QA49 BUG-001: an org outside the session's memberships rendered the full
  // workspace (nav + case wizard) with only per-query errors. Now a wall.
  await page.goto('/org/00000000-0000-0000-0000-000000000000/cases');
  await expect(page.getByRole('heading', { name: /do not have permission/i })).toBeVisible({ timeout: 15000 });
  await expect(page.locator('aside a.sidebar-link')).toHaveCount(0);
  await expect(page.getByText('00000000-0000-0000-0000-000000000000')).toBeVisible();
  await page.getByRole('link', { name: /Select organization/i }).click();
  await expect(page).toHaveURL(/\/gate|\/orgs\/new|\/org\//, { timeout: 15000 });
  // The real org still opens normally afterwards.
  await page.goto(`/org/${seed.orgId}/cases`);
  await expect(page.getByRole('heading', { name: /Cases/i }).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('locale fonts resolve to the designed stacks', async ({ page, request }) => {
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `shellfont-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.setViewportSize({ width: 1440, height: 900 });
  for (const [lang, family, weight] of [
    ['fa', 'Vazirmatn', '700'],
    ['en', 'Inter', '700'],
  ] as const) {
    await page.addInitScript((l) => localStorage.setItem('dl.lang', l), lang);
    await page.goto(`/org/${seed.orgId}/release`);
    await expect(page.getByRole('heading').first()).toBeVisible({ timeout: 20000 });
    const computed = await page.evaluate(() => {
      const h1 = document.querySelector('h1');
      return h1 ? getComputedStyle(h1).fontFamily : '';
    });
    expect(computed, `${lang} h1 stack`).toContain(family);
    const loaded = await page.evaluate(
      ([fam, w]) =>
        (document as Document & { fonts?: { check(s: string): boolean } }).fonts?.check(`${w} 16px "${fam}"`) ?? false,
      [family, weight] as const,
    );
    expect(loaded, `${lang} ${family} ${weight} loaded`).toBe(true);
  }
  expect(errors, 'console pageerrors').toEqual([]);
});
