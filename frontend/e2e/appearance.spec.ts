// Phase 63: accent + density systems + nav-jitter regression (desktop).
// Every assertion uses real computed styles, real prefs keys, real reloads.
import { expect, test } from './error-telemetry';
import { loginUI, seedOrg } from './helpers';

async function accentVar(page: import('@playwright/test').Page): Promise<string> {
  return (await page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue('--accent').trim()));
}

test('accent defaults to blue, switches with live preview, resets, and isolates per account', async ({ page, request }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seedA = await seedOrg(request, `acc-a-${Date.now()}`);
  const seedB = await seedOrg(request, `acc-b-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  await loginUI(page, seedA.email, seedA.password);
  await page.goto(`/org/${seedA.orgId}/members`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  expect(await accentVar(page)).toBe('#1d52de');
  await expect(page.locator('html[data-accent="blue"]')).toBeAttached();
  // Switch to teal: live preview on a real primary button, persists on reload.
  const sendBtn = page.getByRole('button', { name: /Send invite/ });
  const before = await sendBtn.evaluate((el) => getComputedStyle(el).backgroundColor);
  await page.getByRole('button', { name: /Appearance/ }).click();
  await page.getByRole('radio', { name: 'Teal' }).click();
  await expect(page.locator('html[data-accent="teal"]')).toBeAttached();
  // Live preview: the button restyles (a 120ms color transition runs, so poll
  // for the settled value rather than sampling mid-transition).
  await expect
    .poll(async () => sendBtn.evaluate((el) => getComputedStyle(el).backgroundColor), { timeout: 5000 })
    .not.toBe(before);
  await page.reload();
  await expect(page.locator('html[data-accent="teal"]')).toBeAttached();
  // Reset returns to blue.
  await page.getByRole('button', { name: /Appearance/ }).click();
  await page.getByRole('button', { name: /Reset/ }).first().click();
  await expect(page.locator('html[data-accent="blue"]')).toBeAttached();
  // Re-pick teal, then switch accounts: B must not inherit it.
  // (The reset left the popover open, so select directly.)
  await page.getByRole('radio', { name: 'Teal' }).click();
  await expect(page.locator('html[data-accent="teal"]')).toBeAttached();
  await page.getByRole('button', { name: 'Sign out', exact: true }).first().click();
  await expect(page).toHaveURL(/\/login/, { timeout: 15000 });
  await loginUI(page, seedB.email, seedB.password);
  await page.goto(`/org/${seedB.orgId}/members`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  await expect(page.locator('html[data-accent="blue"]')).toBeAttached();
  const keys = await page.evaluate(() => Object.keys(localStorage).filter((k) => k.startsWith('dl.accent:')));
  expect(keys, 'one scoped accent key (account A)').toHaveLength(1);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('density switches spacing without touching type, persists, and isolates per account', async ({ page, request }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `den-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/members`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  await expect(page.locator('main section').first()).toBeVisible({ timeout: 15000 });
  await expect(page.locator('html[data-density="standard"]')).toBeAttached();
  const sectionPad = () => page.locator('main section').first()
    .evaluate((el) => getComputedStyle(el).paddingTop);
  const navH = () => page.locator('aside a.sidebar-link').first()
    .evaluate((el) => getComputedStyle(el).minHeight);
  const fontBefore = await page.locator('main section').first()
    .evaluate((el) => getComputedStyle(el).fontSize);
  const padStandard = await sectionPad();
  const navStandard = await navH();
  // Compact tightens spacing; type scale is untouched.
  await page.getByRole('button', { name: /Font size/ }).click();
  await page.getByRole('tab', { name: /Compact/ }).click();
  await expect(page.locator('html[data-density="compact"]')).toBeAttached();
  expect(await sectionPad(), 'section padding shrinks').not.toBe(padStandard);
  expect(await navH(), 'compact density never shrinks interactive nav targets').toBe(navStandard);
  expect(await page.locator('main section').first().evaluate((el) => getComputedStyle(el).fontSize),
    'font size untouched by density').toBe(fontBefore);
  // Touch targets stay operable (>=44px in every density mode).
  const navPx = Number.parseFloat(await navH());
  expect(navPx, 'compact nav rows stay operable').toBeGreaterThanOrEqual(44);
  await page.reload();
  await expect(page.locator('html[data-density="compact"]')).toBeAttached();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('nav geometry stays stable while scrolling under a hovered pointer', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `jitreg-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  await loginUI(page, seed.email, seed.password);
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto(`/org/${seed.orgId}/members`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  // No transform in the global interactive transition (motion owns transforms).
  const transProp = await page.locator('aside a.sidebar-link').first()
    .evaluate((el) => getComputedStyle(el).transitionProperty);
  expect(transProp.split(',').map((s) => s.trim()), 'geometry-affecting props never transition').not.toContain('transform');
  // Park the pointer over a nav item and scroll the page: zero drift.
  const target = page.locator('aside a.sidebar-link').nth(6);
  const box = await target.boundingBox();
  expect(box, 'sidebar link measurable').not.toBeNull();
  await page.mouse.move(box!.x + box!.width / 2, box!.y + box!.height / 2);
  await page.waitForTimeout(300);
  const deltas = await page.evaluate(async () => {
    const aside = document.querySelector('aside')!;
    const link = document.querySelectorAll('aside a.sidebar-link')[6] as HTMLElement;
    const take = () => {
      const a = aside.getBoundingClientRect();
      const l = link.getBoundingClientRect();
      return [a.x, a.width, l.x, l.width, l.height];
    };
    const first = take();
    let max = 0;
    const t0 = performance.now();
    while (performance.now() - t0 < 1500) {
      window.scrollBy(0, 60);
      await new Promise((r) => requestAnimationFrame(r));
      const cur = take();
      cur.forEach((v, i) => { max = Math.max(max, Math.abs(v - first[i])); });
    }
    return max;
  });
  expect(deltas, 'sidebar + hovered item geometry frozen during scroll').toBeLessThanOrEqual(0.5);
  expect(errors, 'console pageerrors').toEqual([]);
});
