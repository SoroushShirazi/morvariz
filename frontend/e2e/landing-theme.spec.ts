import { test, expect } from '@playwright/test';

for (const theme of ['light', 'dark']) {
  test(`journey labels visible in ${theme} app theme`, async ({ page }) => {
    await page.goto('/welcome');
    await page.waitForSelector('[data-testid="hero-tooth-canvas"], [data-testid="hero-tooth-fallback"]', { timeout: 30000 });
    await page.evaluate(() => window.scrollTo(0, 0));
    const colors = await page.evaluate(async (t) => {
      document.documentElement.setAttribute('data-theme', t);
      await new Promise((r) => setTimeout(r, 400));
      const btns = Array.from(document.querySelectorAll('button[id^="journey-step-"]'));
      return {
        theme: t,
        rows: btns.slice(0, 4).map((b) => ({
          text: (b.textContent || '').trim().slice(0, 18),
          color: getComputedStyle(b).color,
        })),
      };
    }, theme);
    console.log('THEME:' + JSON.stringify(colors));
    const rows = (colors as { rows: { text: string; color: string }[] }).rows;
    expect(rows.length).toBeGreaterThan(0);
    // --m-ink is theme-independent: every step label stays readable on the
    // light rail in both app themes (the reported white-on-white bug).
    // Inactive rows are near-black ink; the active row is the teal accent.
    for (const r of rows) {
      expect(['rgb(10, 10, 10)', 'rgb(13, 78, 81)']).toContain(r.color);
    }
  });
}
