// App-shell hardening: keyboard traversal, RTL shells, focus visibility and
// shell-level states (403 permissions, expired session, unreachable API),
// touch targets, landmarks, reduced motion and overflow safety.
//
// Mocks happen at the network level only (Playwright routes); no page is
// edited to simulate a state. Real backend otherwise (seedOrg + loginUI).

import { test, expect } from './error-telemetry';
import { seedOrg, loginUI } from './helpers';

const CAMEL_KEY = /^[a-z]+[A-Z][a-zA-Z]*$/;

async function loginEn(page: import('@playwright/test').Page, seed: { email: string; password: string }) {
  await loginUI(page, seed.email, seed.password);
}

test('skip link is the first tab stop and moves focus into the page', async ({ page, request }) => {
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'en');
    localStorage.setItem('dl.theme', 'light');
  });
  const seed = await seedOrg(request, `shellskip-${Date.now()}`);
  await loginEn(page, seed);
  await page.goto(`/org/${seed.orgId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 20000 });

  await page.evaluate(() => (document.activeElement as HTMLElement | null)?.blur());
  await page.keyboard.press('Tab');
  const skip = page.locator('a[href="#main-content"]');
  await expect(skip).toBeFocused();
  const outline = await skip.evaluate((el) => {
    const cs = getComputedStyle(el);
    return { width: cs.outlineWidth, style: cs.outlineStyle };
  });
  expect(outline.style, 'skip link must show a visible focus ring').not.toBe('none');
  expect(outline.width, 'skip link must show a visible focus ring').not.toBe('0px');

  await page.keyboard.press('Enter');
  await expect(page.locator('#main-content')).toBeFocused();
});

const LOCALES = [
  { lang: 'fa', dir: 'rtl' },
  { lang: 'ar', dir: 'rtl' },
  { lang: 'en', dir: 'ltr' },
  { lang: 'de', dir: 'ltr' },
] as const;

for (const { lang, dir } of LOCALES) {
  test(`shell in ${lang}: dir=${dir}, translated nav labels, no raw keys, no overflow`, async ({ page, request }, testInfo) => {
    test.skip(testInfo.project.name !== 'desktop-1280', 'desktop sidebar surface');
    await page.addInitScript((l: string) => {
      localStorage.setItem('dl.lang', l);
      localStorage.setItem('dl.theme', 'light');
    }, lang);
    const seed = await seedOrg(request, `shellrtl-${lang}-${Date.now()}`);
    await loginEn(page, seed);
    await page.goto(`/org/${seed.orgId}`);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 20000 });

    await expect(page.locator('html')).toHaveAttribute('dir', dir);
    await expect(page.locator('html')).toHaveAttribute('lang', lang);

    const labels = await page
      .locator('#app-sidebar a.sidebar-link')
      .evaluateAll((els) => els.map((e) => (e.textContent ?? '').trim().replace(/\s+/g, ' ')));
    expect(labels.length, 'sidebar must expose its links').toBeGreaterThan(10);
    for (const label of labels) {
      expect(label.length, 'nav label must never be blank').toBeGreaterThan(0);
      expect(label, `raw i18n key leaked into nav: ${label}`).not.toMatch(CAMEL_KEY);
      expect(label, `raw key path leaked into nav: ${label}`).not.toContain('.');
    }

    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    );
    expect(overflow, 'long localized labels must not widen the page').toBeLessThanOrEqual(1);

    // Zero letter-spacing on Persian/Arabic script (joins break otherwise).
    const spacing = await page
      .locator('#app-sidebar a.sidebar-link')
      .first()
      .evaluate((el) => getComputedStyle(el).letterSpacing);
    if (dir === 'rtl') expect(['normal', '0px']).toContain(spacing);
  });
}

test('403 on effective-permissions keeps the workspace, hides admin nav', async ({ page, request }, testInfo) => {
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'en');
    localStorage.setItem('dl.theme', 'light');
  });
  const seed = await seedOrg(request, `shell403-${Date.now()}`);
  await loginEn(page, seed);
  await page.route('**/effective-permissions', (route) =>
    route.fulfill({
      status: 403,
      contentType: 'application/json',
      body: JSON.stringify({ title: 'Forbidden', status: 403, code: 'forbidden' }),
    }),
  );
  await page.goto(`/org/${seed.orgId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 20000 });

  const sidebar = page.locator('#app-sidebar');
  if (testInfo.project.name === 'mobile-390') {
    // No sidebar on small viewports: the bottom nav is the workspace chrome.
    await expect(page.locator('#app-bottomnav')).toBeVisible();
    await expect(page.getByRole('link', { name: 'Audit', exact: true })).toHaveCount(0);
  } else {
    await expect(sidebar.getByRole('link', { name: 'Cases' })).toBeVisible();
    await expect(sidebar.getByRole('link', { name: 'Members', exact: true })).toHaveCount(0);
    await expect(sidebar.getByRole('link', { name: 'Audit', exact: true })).toHaveCount(0);
  }
  // The wall for foreign org ids still applies — this is permission scoping,
  // not an access wall: the workspace itself stays mounted. The desktop sidebar
  // is the surface for this check (mobile hides it by design).
  if (testInfo.project.name !== 'mobile-390') {
    await expect(sidebar.locator('a.sidebar-link').first()).toBeVisible();
  }
});

test('expired session during navigation returns to login with a resume target', async ({ page, request }) => {
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'en');
    localStorage.setItem('dl.theme', 'light');
  });
  const seed = await seedOrg(request, `shellexp-${Date.now()}`);
  await loginEn(page, seed);
  await page.route('**/effective-permissions', (route) =>
    route.fulfill({
      status: 401,
      contentType: 'application/json',
      body: JSON.stringify({ title: 'Unauthorized', status: 401, code: 'unauthorized' }),
    }),
  );
  await page.route('**/auth/refresh', (route) =>
    route.fulfill({
      status: 401,
      contentType: 'application/json',
      body: JSON.stringify({ title: 'Unauthorized', status: 401, code: 'unauthorized' }),
    }),
  );
  await page.goto(`/org/${seed.orgId}/cases`);
  await expect(page).toHaveURL(/\/login\?next=/, { timeout: 20000 });
  await expect(page.locator('#app-sidebar')).toHaveCount(0);
  await expect(page.locator('form input[type="password"]')).toBeVisible();
});

test('unreachable API surfaces an honest error state, never a blank page', async ({ page, request }, testInfo) => {
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'en');
    localStorage.setItem('dl.theme', 'light');
  });
  const seed = await seedOrg(request, `shelldown-${Date.now()}`);
  await loginEn(page, seed);
  await page.goto(`/org/${seed.orgId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 20000 });

  await page.route('**/api/v1/**', (route) => route.abort('failed'));
  await page.goto(`/org/${seed.orgId}/cases`);
  await expect(page.getByRole('alert').first()).toBeVisible({ timeout: 20000 });
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  if (testInfo.project.name === 'mobile-390') {
    await expect(page.locator('#app-bottomnav')).toBeVisible();
  } else {
    await expect(page.locator('#app-sidebar')).toBeVisible();
  }
});

test('mobile drawer traps Tab, closes on Escape and returns focus', async ({ page, request }, testInfo) => {
  test.skip(testInfo.project.name !== 'mobile-390', 'mobile drawer surface');
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'en');
    localStorage.setItem('dl.theme', 'light');
  });
  const seed = await seedOrg(request, `shelldrawer-${Date.now()}`);
  await loginEn(page, seed);
  await page.goto(`/org/${seed.orgId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 20000 });

  const more = page.getByRole('button', { name: 'More' });
  await more.click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible();
  await expect(page.locator('#main-content')).toHaveAttribute('inert', '');

  // Close button takes focus on open; Tab wrap is verified edge-to-edge.
  await expect(dialog.locator('button').first()).toBeFocused();
  await page.evaluate(() => {
    const root = document.querySelector('[role="dialog"]') as HTMLElement;
    const items = Array.from(
      root.querySelectorAll<HTMLElement>(
        'a[href], button:not(:disabled), input:not(:disabled), select:not(:disabled), textarea:not(:disabled), [tabindex]:not([tabindex="-1"])',
      ),
    ).filter((el) => el.getClientRects().length > 0);
    items[items.length - 1].focus();
  });
  await page.keyboard.press('Tab');
  await expect(dialog.locator('button').first()).toBeFocused();
  await page.keyboard.press('Shift+Tab');
  const lastFocused = await page.evaluate(() => {
    const root = document.querySelector('[role="dialog"]') as HTMLElement;
    const items = Array.from(
      root.querySelectorAll<HTMLElement>(
        'a[href], button:not(:disabled), input:not(:disabled), select:not(:disabled), textarea:not(:disabled), [tabindex]:not([tabindex="-1"])',
      ),
    ).filter((el) => el.getClientRects().length > 0);
    return document.activeElement === items[items.length - 1];
  });
  expect(lastFocused, 'Shift+Tab from the first control must wrap to the last').toBe(true);

  await page.keyboard.press('Escape');
  await expect(dialog).toBeHidden();
  await expect(more).toBeFocused();
});

test('fa mobile: no horizontal overflow and 44px bottom-nav targets', async ({ page, request }, testInfo) => {
  test.skip(testInfo.project.name !== 'mobile-390', 'mobile overflow surface');
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'fa');
    localStorage.setItem('dl.theme', 'light');
  });
  const seed = await seedOrg(request, `shellfam-${Date.now()}`);
  await loginEn(page, seed);
  await page.goto(`/org/${seed.orgId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 20000 });
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');

  const overflow = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
  );
  expect(overflow, 'Persian labels must not widen a 390px viewport').toBeLessThanOrEqual(1);

  const targets = await page
    .locator('#app-bottomnav button, #app-bottomnav a')
    .evaluateAll((els) => els.map((e) => e.getBoundingClientRect().height));
  expect(targets.length).toBeGreaterThan(0);
  for (const h of targets) expect(h, 'bottom-nav target below 44px').toBeGreaterThanOrEqual(43.5);

  // Full hierarchy inside the drawer: long labels wrap/truncate inside the panel.
  // Structural selector: the drawer trigger is the only bottom-nav button, so
  // this never depends on a translated label's exact Unicode form.
  await page.locator('#app-bottomnav button').last().click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible();
  const drawerOverflow = await dialog.evaluate(
    (el) => el.scrollWidth - el.clientWidth,
  );
  expect(drawerOverflow, 'drawer labels must not overflow the panel').toBeLessThanOrEqual(1);
  const drawerLabels = await (async () => {
    // Groups start collapsed; expand them all so the full hierarchy is
    // reachable and every rendered label can be validated. This is also the
    // real user path: the drawer is the only mobile entry to deeper modules.
    const toggles = dialog.locator('button[aria-controls^="nav-group-panel-"]');
    const n = await toggles.count();
    for (let i = 0; i < n; i += 1) {
      const t = toggles.nth(i);
      if ((await t.getAttribute('aria-expanded')) === 'false') await t.click();
    }
    return dialog.locator('a').evaluateAll((els) => els.map((e) => (e.textContent ?? '').trim()));
  })();
  expect(drawerLabels.length).toBeGreaterThan(10);
  for (const label of drawerLabels) {
    expect(label, `raw i18n key leaked into drawer: ${label}`).not.toMatch(CAMEL_KEY);
  }
  await page.keyboard.press('Escape');
});

test('reduced motion: no layout-property transitions, targets stay operable', async ({ page, request }, testInfo) => {
  test.skip(testInfo.project.name !== 'desktop-1280', 'desktop motion surface');
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'en');
    localStorage.setItem('dl.theme', 'light');
  });
  const seed = await seedOrg(request, `shellrm-${Date.now()}`);
  await loginEn(page, seed);
  await page.goto(`/org/${seed.orgId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 20000 });

  expect(await page.evaluate(() => matchMedia('(prefers-reduced-motion: reduce)').matches)).toBe(true);
  const sidebarMotion = await page.locator('#app-sidebar').evaluate((el) => {
    const cs = getComputedStyle(el);
    return { property: cs.transitionProperty, duration: cs.transitionDuration };
  });
  expect(sidebarMotion.property, 'sidebar must not animate layout properties').not.toContain('width');

  const heights = await page
    .locator('#app-sidebar a.sidebar-link')
    .evaluateAll((els) => els.slice(0, 12).map((e) => e.getBoundingClientRect().height));
  expect(heights.length).toBeGreaterThan(0);
  for (const h of heights) expect(h, 'sidebar target below 44px').toBeGreaterThanOrEqual(43.5);
});
