/*
 * Render Agent 07 Three.js specimens at 1080x1350 (Case Room size).
 * Pattern follows Morvariz-Content-Studio/00-Brand-System/templates/compose-case-room.cjs:
 * playwright chromium channel 'chrome', viewport 1080x1350, deviceScaleFactor 1.
 *
 * Run: node docs/creative-redesign/3d-specimens/render-stills.cjs [--only=arch-hero-paper]
 */
const fs = require('node:fs');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { chromium } = require(path.resolve(__dirname, '../../../frontend/node_modules/playwright'));

const JOBS = [
  { id: 'arch-hero-paper', html: 'dental-arch.html', q: 'view=hero&bg=paper', out: 'illustrative-arch-hero-paper.jpg', type: 'jpeg' },
  { id: 'arch-front-dark', html: 'dental-arch.html', q: 'view=front&bg=dark', out: 'illustrative-arch-front-dark.jpg', type: 'jpeg' },
  { id: 'arch-hero-alpha', html: 'dental-arch.html', q: 'view=hero&bg=alpha', out: 'illustrative-arch-hero-transparent.png', type: 'png' },
  { id: 'crown-hero-paper', html: 'crown-still-life.html', q: 'view=hero&bg=paper', out: 'illustrative-crown-still-life-paper.jpg', type: 'jpeg' },
  { id: 'crown-front-dark', html: 'crown-still-life.html', q: 'view=front&bg=dark', out: 'illustrative-crown-still-life-dark.jpg', type: 'jpeg' },
  { id: 'crown-hero-alpha', html: 'crown-still-life.html', q: 'view=hero&bg=alpha', out: 'illustrative-crown-still-life-transparent.png', type: 'png' },
];

(async () => {
  const onlyArg = process.argv.find((a) => a.startsWith('--only='));
  const only = onlyArg ? onlyArg.slice(7).split(',').map((s) => s.trim()) : null;
  const jobs = only ? JOBS.filter((j) => only.includes(j.id)) : JOBS;
  const browser = await chromium.launch({ channel: 'chrome', headless: true, args: ['--allow-file-access-from-files'] });
  const page = await browser.newPage({ viewport: { width: 1080, height: 1350 }, deviceScaleFactor: 1 });
  page.on('console', (msg) => { if (msg.type() === 'error') console.log(`[page] ${msg.text()}`); });
  page.on('pageerror', (err) => console.log(`[pageerror] ${err.message}`));
  try {
    for (const job of jobs) {
      const url = `${pathToFileURL(path.join(__dirname, job.html)).href}?${job.q}`;
      await page.goto(url, { waitUntil: 'load', timeout: 30000 });
      await page.waitForFunction(() => window.__threeReady === true, null, { timeout: 30000 });
      await page.waitForTimeout(250);
      const outFile = path.join(__dirname, job.out);
      const shot = { path: outFile, type: job.type, animations: 'disabled' };
      if (job.type === 'jpeg') shot.quality = 94;
      if (job.type === 'png') shot.omitBackground = true;
      await page.screenshot(shot);
      const kb = Math.round(fs.statSync(outFile).size / 1024);
      console.log(`${job.id}: ${job.out} (${kb} KB)`);
    }
  } finally {
    await browser.close();
  }
})().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
