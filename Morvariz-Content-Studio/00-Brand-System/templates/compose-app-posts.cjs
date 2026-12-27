/*
 * Composes extra Persian Instagram posts (1080x1350) from genuine
 * Content Studio captures of the Morvariz web application itself.
 *
 * Screenshots are placed as <img>; overlays are editorial only
 * (brand, label, headline, source line).
 *
 * Run: node Morvariz-Content-Studio/00-Brand-System/templates/compose-app-posts.cjs
 */
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { chromium } = require(path.resolve(__dirname, '../../../frontend/node_modules/playwright'));

const ROOT = path.resolve(__dirname, '../../..');
const RAW = path.resolve(__dirname, '../../02-Raw-Captures/raw');
const POSTS = path.resolve(__dirname, '../../03-Processed-Assets/posts/fa');

const fileUrl = (p) => pathToFileURL(p).href;
const font = (name, file) => fileUrl(path.join(ROOT, 'frontend/public/fonts', file));
const icon = fileUrl(path.join(ROOT, 'frontend/public/icons/icon-192.png'));
const shot = (...parts) => fileUrl(path.join(RAW, ...parts));

const css = `
  @font-face { font-family:'Manrope'; src:url('${font('Manrope', 'Manrope-latin-700.woff2')}') format('woff2'); font-weight:700; font-style:normal; }
  @font-face { font-family:'Manrope'; src:url('${font('Manrope', 'Manrope-latin-800.woff2')}') format('woff2'); font-weight:800; font-style:normal; }
  @font-face { font-family:'Vazirmatn'; src:url('${font('Vazirmatn', 'Vazirmatn-arabic-400.woff2')}') format('woff2'); font-weight:400; font-style:normal; }
  @font-face { font-family:'Vazirmatn'; src:url('${font('Vazirmatn', 'Vazirmatn-arabic-700.woff2')}') format('woff2'); font-weight:700; font-style:normal; }
  :root{
    --night:#081226; --night2:#0d2140; --teal:#007477; --teal-deep:#0d4e51; --cream:#f6f8f7;
    --paper:#ffffff; --ink:#0a0a0a; --body:#404d4d; --line:#e2e9e8; --cyan:#5eead4; --night-body:#b9c7e2;
    --font:'Vazirmatn', 'Segoe UI', Tahoma, sans-serif;
  }
  *{box-sizing:border-box}
  html,body{margin:0;padding:0;background:var(--cream);color:var(--ink);font-family:var(--font);-webkit-font-smoothing:antialiased}
  body{overflow:hidden}
  .canvas{position:relative;overflow:hidden}
  .post{width:1080px;height:1350px;padding:64px 64px 52px;display:flex;flex-direction:column}
  .top{display:flex;align-items:center;justify-content:space-between;gap:24px;min-height:54px}
  .brand{display:flex;align-items:center;gap:16px;font-weight:800;font-size:26px;letter-spacing:0;direction:ltr}
  .brand img{width:44px;height:44px;border-radius:12px;display:block}
  .issue{font-size:15px;line-height:1.2;color:var(--body);text-align:left;direction:ltr;letter-spacing:0.12em;font-weight:700;white-space:nowrap}
  .eyebrow{font-size:17px;line-height:1.2;font-weight:700;letter-spacing:0;color:var(--teal)}
  .headline{font-size:58px;line-height:1.12;letter-spacing:0;font-weight:700;margin:14px 0 0;max-width:930px}
  .sub{font-size:23px;line-height:1.65;color:var(--body);margin:18px 0 0;max-width:900px}
  .shot-card{background:var(--paper);border:1px solid var(--line);border-radius:22px;overflow:hidden;box-shadow:0 18px 45px rgba(8,18,38,.08);margin-top:34px}
  .shot-card img{display:block;width:100%;height:auto}
  .meta{display:flex;gap:12px;align-items:center;flex-wrap:wrap;margin-top:18px;font-size:15px;color:#5f6f81;direction:ltr;letter-spacing:0.02em}
  .meta .dot{width:5px;height:5px;border-radius:50%;background:var(--teal);display:inline-block}
  .footer{margin-top:auto;padding-top:24px;border-top:1px solid var(--line);display:flex;align-items:center;justify-content:space-between;gap:20px;font-size:14px;color:#5f6f81;letter-spacing:0.04em}
  .footer b{color:var(--ink);letter-spacing:0.12em}
  .night{background:var(--night);color:#eef4ff}
  .night .eyebrow{color:var(--cyan)}
  .night .sub{color:var(--night-body)}
  .night .issue{color:#b9c7e2}
  .night .footer{color:#b9c7e2;border-top-color:rgba(148,197,255,.16)}
  .night .footer b{color:#eef4ff}
  .night .brand{color:#eef4ff}
  .phone{width:452px;margin:28px auto 0;border-radius:38px;border:10px solid #1b2b4a;box-shadow:0 26px 70px rgba(0,0,0,.5);overflow:hidden;background:#fff}
  .phone img{display:block;width:100%;height:auto}
`;

const posts = [
  {
    id: 'post-06-finance-truth',
    kind: 'product',
    theme: '',
    issue: 'FINANCE / 06',
    eyebrow: 'بازرگانی و مالی',
    headline: 'مالی از دل صورت‌حساب‌های واقعی.',
    sub: 'وضعیت مطالبات از صورت‌حساب‌ها خوانده می‌شود و پیش‌بینی نقدینگی مرز خودش را می‌گوید: برآورد است، نه ماندهٔ قطعی.',
    image: shot('derived', 'crop-finance-wide.png'),
    alt: 'نمای مالی Morvariz با فیلتر تاریخ و کلینیک و کارت‌های وضعیت صورت‌حساب‌ها',
    meta: 'نمای مالی · صورت‌حساب‌های نمایشی · دادهٔ ساختگی',
    footer: 'مالی · شواهد زنده',
    source: 'desktop-12-finance-top.png',
    crop: 'x=35 y=285 w=1085 h=575',
  },
  {
    id: 'post-07-action-first',
    kind: 'phone',
    theme: 'night',
    issue: 'HOME / 07',
    eyebrow: 'خانه',
    headline: 'اول ببین امروز چه چیزی نیازمند اقدام است.',
    sub: 'صفحهٔ خانه به‌جای نمودارهای تزئینی، کارهای نیازمند اقدام و مسیر شروع کار را نشان می‌دهد.',
    image: shot('derived', 'crop-mobile-home.png'),
    alt: 'صفحهٔ خانهٔ Morvariz روی موبایل با کارت نیازمند اقدام و میان‌برهای شروع کار',
    meta: 'نمای موبایل · فضای کاری نمایشی · دادهٔ ساختگی',
    footer: 'خانه · نمای عملیات',
    source: 'mobile-04-home.png',
    crop: 'x=0 y=0 w=780 h=1050',
  },
];

function productPost(c) {
  return `<div class="canvas post ${c.theme}">
    <div class="top"><div class="brand"><img src="${icon}" alt="">MORVARIZ</div><div class="issue">${c.issue}</div></div>
    <div style="margin-top:34px"><div class="eyebrow">${c.eyebrow}</div><h1 class="headline">${c.headline}</h1><p class="sub">${c.sub}</p></div>
    <div class="shot-card"><img src="${c.image}" alt="${c.alt}"></div>
    <div class="meta"><span class="dot"></span><span>${c.meta}</span></div>
    <div class="footer"><span><b>MORVARIZ</b> · نمای واقعی محصول</span><span>${c.footer}</span></div>
  </div>`;
}

function phonePost(c) {
  return `<div class="canvas post ${c.theme}">
    <div class="top"><div class="brand"><img src="${icon}" alt="">MORVARIZ</div><div class="issue">${c.issue}</div></div>
    <div style="margin-top:30px"><div class="eyebrow">${c.eyebrow}</div><h1 class="headline">${c.headline}</h1><p class="sub">${c.sub}</p></div>
    <div class="phone"><img src="${c.image}" alt="${c.alt}"></div>
    <div class="meta"><span class="dot"></span><span>${c.meta}</span></div>
    <div class="footer"><span><b>MORVARIZ</b> · نمای واقعی محصول</span><span>${c.footer}</span></div>
  </div>`;
}

(async () => {
  fs.mkdirSync(POSTS, { recursive: true });
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'morvariz-post-'));
  const browser = await chromium.launch({ channel: 'chrome', headless: true, args: ['--allow-file-access-from-files'] });
  const page = await browser.newPage({ viewport: { width: 1080, height: 1350 }, deviceScaleFactor: 1 });
  try {
    for (const item of posts) {
      const body = item.kind === 'phone' ? phonePost(item) : productPost(item);
      const html = `<!doctype html><html lang="fa" dir="rtl"><head><meta charset="utf-8"><title>${item.id}</title><style>${css}</style></head><body>${body}</body></html>`;
      const htmlFile = path.join(tmpDir, `${item.id}.html`);
      fs.writeFileSync(htmlFile, html, 'utf8');
      await page.goto(pathToFileURL(htmlFile).href, { waitUntil: 'load' });
      await page.evaluate(async () => {
        await document.fonts.ready;
        await Promise.all(
          Array.from(document.images).map((img) =>
            img.complete
              ? Promise.resolve()
              : new Promise((resolve) => {
                  img.addEventListener('load', resolve, { once: true });
                  img.addEventListener('error', resolve, { once: true });
                }),
          ),
        );
      });
      await page.waitForTimeout(350);
      const outFile = path.join(POSTS, `${item.id}.png`);
      await page.screenshot({ path: outFile, animations: 'disabled' });
      console.log(`${item.id} -> ${path.relative(ROOT, outFile)} (${fs.statSync(outFile).size} bytes)`);
    }
  } finally {
    await browser.close();
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
})().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
