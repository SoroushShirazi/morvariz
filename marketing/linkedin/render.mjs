// Renders the LinkedIn decks to PNG (2x) and PDF using the system Chrome.
// Run from anywhere: `node marketing/linkedin/render.mjs`
import { createRequire } from 'node:module';
import { fileURLToPath, pathToFileURL } from 'node:url';
import path from 'node:path';
import { mkdir } from 'node:fs/promises';

const require = createRequire(new URL('../../frontend/package.json', import.meta.url));
let playwright;
try {
  playwright = require('playwright');
} catch {
  playwright = require('playwright-core');
}
const { chromium } = playwright;

const here = path.dirname(fileURLToPath(import.meta.url));
const out = path.join(here, 'out');
await mkdir(out, { recursive: true });

const decks = [
  { file: 'carousel-a', width: 1080, height: 1350 },
  { file: 'carousel-b', width: 1080, height: 1350 },
  { file: 'quote-cards', width: 1080, height: 1080 },
];

const browser = await chromium.launch({ channel: 'chrome' });
try {
  for (const deck of decks) {
    const page = await browser.newPage({
      viewport: { width: deck.width, height: deck.height },
      deviceScaleFactor: 2,
    });
    await page.goto(pathToFileURL(path.join(here, `${deck.file}.html`)).href, { waitUntil: 'load' });
    await page.evaluate(() => document.fonts.ready);
    await page.waitForTimeout(250);

    const slides = page.locator('.slide');
    const count = await slides.count();
    if (count === 0) throw new Error(`${deck.file}: no .slide found`);

    for (let i = 0; i < count; i++) {
      const name = `${deck.file}-${String(i + 1).padStart(2, '0')}.png`;
      await slides.nth(i).screenshot({ path: path.join(out, name) });
      console.log(`png  ${name}`);
    }

    await page.pdf({
      path: path.join(out, `${deck.file}.pdf`),
      width: `${deck.width}px`,
      height: `${deck.height}px`,
      margin: { top: '0', right: '0', bottom: '0', left: '0' },
      printBackground: true,
      preferCSSPageSize: true,
    });
    console.log(`pdf  ${deck.file}.pdf (${count} pages)`);
    await page.close();
  }
} finally {
  await browser.close();
}
