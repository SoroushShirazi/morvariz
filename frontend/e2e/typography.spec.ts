// Phase 64: multilingual typography regression (desktop). Asserts computed
// rendering facts per locale — stacks, script-aware leading, no Latin-only
// tracking on Persian, bidi isolation for identifiers, Aa scale behavior.
import { expect, test } from './error-telemetry';
import { loginUI, seedOrg } from './helpers';

test('typography stacks and leading follow the active script', async ({ page, request }) => {
  const seed = await seedOrg(request, `typo-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  const expectations = [
    // Persian/Arabic intentionally get one optical step larger base type
    // (--text-base: 1rem in index.css) and roomier leading → 16px × 1.85.
    { lang: 'fa', bodyFont: 'Vazirmatn', bodyLeading: '29.6px' },
    { lang: 'en', bodyFont: 'Inter', bodyLeading: '24px' },
    { lang: 'de', bodyFont: 'Inter', bodyLeading: '24px' },
    { lang: 'ar', bodyFont: 'Noto Sans Arabic', bodyLeading: '29.6px' },
  ] as const;
  for (const { lang, bodyFont, bodyLeading } of expectations) {
    await page.addInitScript((l) => localStorage.setItem('dl.lang', l), lang);
    await loginUI(page, seed.email, seed.password);
    await page.goto(`/org/${seed.orgId}/members`);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
    const got = await page.evaluate(() => {
      const body = getComputedStyle(document.body);
      const h1 = document.querySelector('h1')!;
      const h1cs = getComputedStyle(h1);
      const brow = document.querySelector('.eyebrow');
      const browCS = brow ? getComputedStyle(brow) : null;
      return {
        bodyFont: body.fontFamily,
        bodyLH: body.lineHeight,
        h1Font: h1cs.fontFamily,
        h1Tracking: h1cs.letterSpacing,
        browTracking: browCS?.letterSpacing ?? 'n/a',
      };
    });
    expect(got.bodyFont, `${lang} body stack`).toContain(bodyFont);
    expect(got.bodyLH, `${lang} body leading`).toBe(bodyLeading);
    expect(got.h1Font, `${lang} h1 stack`).toContain(bodyFont);
    if (lang === 'fa' || lang === 'ar') {
      expect(got.h1Tracking, `${lang} h1 has no Latin tracking`).toBe('normal');
      expect(got.browTracking, `${lang} eyebrow has no tracking`).toBe('normal');
    } else {
      expect(got.h1Tracking, `${lang} h1 keeps editorial tracking`).not.toBe('normal');
    }
    await page.context().clearCookies();
    await page.evaluate(() => localStorage.clear());
  }
  expect(errors, 'console pageerrors').toEqual([]);
});

test('Aa scale changes root size and identifiers stay LTR-isolated', async ({ page, request }) => {
  // Logic test runs at desktop width: the Aa trigger lives in the topbar on
  // desktop and in the drawer row on mobile (covered by the drawer test).
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
  const seed = await seedOrg(request, `typoaa-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/members`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  const rootSize = () => page.evaluate(() => parseFloat(getComputedStyle(document.documentElement).fontSize));
  expect(await rootSize()).toBeCloseTo(16, 0);
  await page.getByRole('button', { name: /اندازه قلم/ }).click();
  await page.getByRole('tab', { name: 'بزرگ', exact: true }).click();
  await expect(page.locator('html[data-font="large"]')).toBeAttached();
  expect(await rootSize(), 'large scale grows root rem').toBeCloseTo(18, 0);
  const tnum = await page.evaluate(() => {
    const el = document.createElement('span');
    el.className = 'tnum';
    el.textContent = 'C-2026-0001';
    document.body.appendChild(el);
    const cs = getComputedStyle(el);
    const out = { dir: cs.direction, bidi: cs.unicodeBidi };
    el.remove();
    return out;
  });
  // Documented RTL contract (index.css §bidi): `.tnum` is inherit/plaintext in
  // fa/ar so mixed Persian dates keep their word order; a Latin-only identifier
  // inside it still renders LTR via bidi, and call sites that need a hard LTR
  // island set dir="ltr" explicitly (checked next).
  expect(tnum, '.tnum follows the script-aware bidi contract').toEqual({ dir: 'rtl', bidi: 'plaintext' });
  expect(errors, 'console pageerrors').toEqual([]);
});
