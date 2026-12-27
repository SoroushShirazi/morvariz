/* V3 contact sheets: one 2x5 sheet per carousel (all 180 slides) + covers sheet. */
const fs = require('node:fs');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { chromium } = require(path.resolve(__dirname, '../../../frontend/node_modules/playwright'));

const ROOT = path.resolve(__dirname, '..', '..', '..');
const OUT = path.join(ROOT, 'deliverables/MORVARIZ-CREATIVE-V4');
const SHEETS = path.join(ROOT, 'docs/creative-v4/visual-qa/contact-sheets');
fs.mkdirSync(SHEETS, { recursive: true });
const dirs = fs.readdirSync(OUT).filter((d) => /^\d{2}-/.test(d)).sort();
const fu = (p) => pathToFileURL(p).href;

(async () => {
  const browser = await chromium.launch({ channel: 'chrome', headless: true, args: ['--allow-file-access-from-files'] });
  const page = await browser.newPage({ viewport: { width: 1120, height: 3520 }, deviceScaleFactor: 1 });
  for (const dir of dirs) {
    const cells = Array.from({ length: 10 }, (_, i) => {
      const n = String(i + 1).padStart(2, '0');
      return `<figure><img src="${fu(path.join(OUT, dir, n + '.jpg'))}"><figcaption>${n}</figcaption></figure>`;
    }).join('');
    const html = `<!doctype html><html><head><meta charset="utf-8"><style>*{box-sizing:border-box;margin:0}body{background:#111;font-family:sans-serif}.grid{display:grid;grid-template-columns:1fr 1fr;gap:10px;padding:10px}figure{position:relative}img{width:100%;display:block}figcaption{position:absolute;top:8px;left:8px;background:#000c;color:#fff;font-size:22px;padding:2px 10px}</style></head><body><div class="grid">${cells}</div></body></html>`;
    const tmp = path.join(SHEETS, '.tmp-sheet.html');
    fs.writeFileSync(tmp, html, 'utf8');
    await page.goto(fu(tmp), { waitUntil: 'load', timeout: 60000 });
    await page.waitForTimeout(700);
    const out = path.join(SHEETS, `contact-${dir}.jpg`);
    await page.screenshot({ path: out, type: 'jpeg', quality: 88, animations: 'disabled' });
    console.log(`sheet ${dir}: ${Math.round(fs.statSync(out).size / 1024)} KB`);
  }
  // covers sheet 6x3
  const cells = dirs.map((dir, i) => `<figure><img src="${fu(path.join(OUT, dir, '01.jpg'))}"><figcaption>${String(i + 1).padStart(2, '0')}</figcaption></figure>`).join('');
  const html2 = `<!doctype html><html><head><meta charset="utf-8"><style>*{box-sizing:border-box;margin:0}body{background:#111;font-family:sans-serif}.grid{display:grid;grid-template-columns:repeat(6,1fr);gap:8px;padding:8px}figure{position:relative}img{width:100%;display:block}figcaption{position:absolute;top:6px;left:6px;background:#000c;color:#fff;font-size:18px;padding:2px 8px}</style></head><body><div class="grid">${cells}</div></body></html>`;
  const tmp = path.join(SHEETS, '.tmp-sheet.html');
  fs.writeFileSync(tmp, html2, 'utf8');
  await page.setViewportSize({ width: 1900, height: 1280 });
  await page.goto(fu(tmp), { waitUntil: 'load', timeout: 60000 });
  await page.waitForTimeout(700);
  const out2 = path.join(SHEETS, 'contact-all-covers.jpg');
  await page.screenshot({ path: out2, type: 'jpeg', quality: 88, animations: 'disabled' });
  console.log(`covers sheet: ${Math.round(fs.statSync(out2).size / 1024)} KB`);
  fs.rmSync(tmp, { force: true });
  await browser.close();
})().catch((e) => { console.error(e); process.exitCode = 1; });
