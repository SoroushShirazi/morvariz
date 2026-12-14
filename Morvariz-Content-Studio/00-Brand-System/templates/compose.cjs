/*
 * Composes Instagram portrait posts (1080x1350) and stories (1080x1920)
 * from the genuine Playwright captures under artifacts/instagram/raw.
 *
 * The screenshot is never redrawn or mocked: it is placed as an <img>.
 * Overlays are clearly editorial (brand label, headline, source line).
 *
 * Run: node artifacts/instagram/scripts/compose.cjs
 */
const fs = require('node:fs');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { chromium } = require(path.resolve(__dirname, '../../../frontend/node_modules/playwright'));

const ROOT = path.resolve(__dirname, '../../..');
const RAW = path.resolve(__dirname, '../raw');
const POSTS = path.resolve(__dirname, '../posts');
const STORIES = path.resolve(__dirname, '../stories');
const GENERATED = path.resolve(__dirname, 'generated');
const REPORT = path.resolve(__dirname, '../report');

for (const d of [POSTS, STORIES, GENERATED, path.join(POSTS, 'fa'), path.join(STORIES, 'fa')]) {
  fs.mkdirSync(d, { recursive: true });
}

const fileUrl = (p) => pathToFileURL(p).href;
const font = (name, file) => fileUrl(path.join(ROOT, 'frontend/public/fonts', file));
const icon = fileUrl(path.join(ROOT, 'frontend/public/icons/icon-192.png'));
const shot = (name) => fileUrl(path.join(RAW, name));

const MANIFEST = [];

function baseCss(lang) {
  const fa = lang === 'fa';
  return `
    @font-face { font-family:'Manrope'; src:url('${font('Manrope', 'Manrope-latin-700.woff2')}') format('woff2'); font-weight:700; font-style:normal; }
    @font-face { font-family:'Manrope'; src:url('${font('Manrope', 'Manrope-latin-800.woff2')}') format('woff2'); font-weight:800; font-style:normal; }
    @font-face { font-family:'Manrope'; src:url('${font('Manrope', 'Manrope-latin-500.woff2')}') format('woff2'); font-weight:500; font-style:normal; }
    @font-face { font-family:'Vazirmatn'; src:url('${font('Vazirmatn', 'Vazirmatn-arabic-400.woff2')}') format('woff2'); font-weight:400; font-style:normal; }
    @font-face { font-family:'Vazirmatn'; src:url('${font('Vazirmatn', 'Vazirmatn-arabic-700.woff2')}') format('woff2'); font-weight:700; font-style:normal; }
    :root{
      --night:#081226; --night2:#0d2140; --teal:#007477; --teal-deep:#0d4e51; --cream:#f6f8f7;
      --paper:#ffffff; --ink:#0a0a0a; --body:#404d4d; --line:#e2e9e8; --cyan:#5eead4; --night-body:#b9c7e2;
      --font: ${fa ? "'Vazirmatn', 'Segoe UI', Tahoma, sans-serif" : "'Manrope', 'Inter', system-ui, sans-serif"};
    }
    *{box-sizing:border-box}
    html,body{margin:0;padding:0;background:var(--cream);color:var(--ink);font-family:var(--font);-webkit-font-smoothing:antialiased}
    body{overflow:hidden}
    .canvas{position:relative;overflow:hidden}
    .post{width:1080px;height:1350px;padding:64px 64px 52px;display:flex;flex-direction:column}
    .story{width:1080px;height:1920px;padding:72px 72px 64px;display:flex;flex-direction:column}
    .top{display:flex;align-items:center;justify-content:space-between;gap:24px;min-height:54px}
    .brand{display:flex;align-items:center;gap:16px;font-weight:800;font-size:26px;letter-spacing:${fa ? '0' : '-0.02em'};direction:ltr}
    .brand img{width:44px;height:44px;border-radius:12px;display:block}
    .issue{font-size:15px;line-height:1.2;color:var(--body);text-align:${fa ? 'left' : 'right'};direction:ltr;letter-spacing:0.12em;font-weight:700;white-space:nowrap}
    .eyebrow{font-size:17px;line-height:1.2;font-weight:700;letter-spacing:${fa ? '0' : '0.16em'};text-transform:${fa ? 'none' : 'uppercase'};color:var(--teal)}
    .headline{font-size:${fa ? '58px' : '68px'};line-height:1.12;letter-spacing:${fa ? '0' : '-0.035em'};font-weight:800;margin:14px 0 0;max-width:900px}
    .sub{font-size:23px;line-height:1.65;color:var(--body);margin:18px 0 0;max-width:880px}
    .shot-card{background:var(--paper);border:1px solid var(--line);border-radius:22px;overflow:hidden;box-shadow:0 18px 45px rgba(8,18,38,.08);margin-top:34px}
    .shot-card img{display:block;width:100%;height:auto}
    .shot-card.dark{box-shadow:0 18px 45px rgba(0,0,0,.24)}
    .meta{display:flex;gap:12px;align-items:center;flex-wrap:wrap;margin-top:18px;font-size:15px;color:#5f6f81;direction:ltr;letter-spacing:0.02em}
    .meta .dot{width:5px;height:5px;border-radius:50%;background:var(--teal);display:inline-block}
    .footer{margin-top:auto;padding-top:24px;border-top:1px solid var(--line);display:flex;align-items:center;justify-content:space-between;gap:20px;font-size:14px;color:#5f6f81;direction:ltr;letter-spacing:0.04em}
    .footer b{color:var(--ink);letter-spacing:0.12em}
    .night{background:var(--night);color:#eef4ff}
    .night .eyebrow{color:var(--cyan)}
    .night .sub{color:var(--night-body)}
    .night .issue{color:#b9c7e2}
    .night .footer{color:#b9c7e2;border-top-color:rgba(148,197,255,.16)}
    .night .footer b{color:#eef4ff}
    .night .brand{color:#eef4ff}
    .teal{background:var(--teal-deep);color:#fff}
    .teal .eyebrow{color:var(--cyan)}
    .teal .sub{color:#d7f0f1}
    .teal .issue{color:#d7f0f1}
    .teal .footer{color:#d7f0f1;border-top-color:rgba(94,234,212,.22)}
    .teal .footer b{color:#fff}
    .teal .meta{color:#d7f0f1}
    .teal .meta .dot{background:var(--cyan)}
    .rule{height:1px;background:rgba(148,197,255,.2);margin:28px 0}
    .metric{font-size:${fa ? '84px' : '104px'};line-height:.95;font-weight:800;letter-spacing:-0.05em;direction:ltr;color:inherit}
    .metric small{font-size:${fa ? '20px' : '26px'};font-weight:700;letter-spacing:0;color:inherit;opacity:.72;display:block;margin-top:12px}
    .shot-card.chart{position:relative}
    .shot-card.chart:before{content:'';position:absolute;inset:0 auto 0 0;width:32px;background:linear-gradient(90deg,#fff 55%,rgba(255,255,255,0));z-index:2;pointer-events:none}
    .brand-hero{width:calc(100% + 128px);height:auto;display:block;margin:30px -64px 0;border-radius:0;background:#0b1830}
    .story-img{width:100%;object-fit:cover;display:block;border-radius:22px;background:#fff}
    .story-copy{margin-top:34px}
    .story-copy .headline{font-size:${fa ? '62px' : '72px'};max-width:960px}
    .swipe{margin-top:auto;display:flex;justify-content:space-between;align-items:center;font-size:15px;letter-spacing:0.08em;color:#5f6f81;direction:ltr}
    .swipe b{color:var(--teal);letter-spacing:0.12em}
    .pill{display:inline-flex;align-items:center;gap:8px;padding:8px 14px;border:1px solid var(--line);border-radius:999px;font-size:14px;color:#5f6f81;background:#fff;direction:ltr}
    .pill i{width:7px;height:7px;border-radius:50%;background:var(--teal);display:block}
    .grid-mark{position:absolute;inset:28px;border:1px solid rgba(148,197,255,.16);border-radius:24px;pointer-events:none}
    .grid-mark:before,.grid-mark:after{content:'';position:absolute;width:26px;height:26px;border:2px solid var(--cyan);opacity:.8}
    .grid-mark:before{left:-1px;top:-1px;border-right:0;border-bottom:0}
    .grid-mark:after{right:-1px;bottom:-1px;border-left:0;border-top:0}
  `;
}

function brandPost(c) {
  return `<div class="canvas post night">
    <div class="top"><div class="brand"><img src="${icon}" alt="">MORVARIZ</div><div class="issue">${c.issue}</div></div>
    <img class="brand-hero" src="${c.image}" alt="Morvariz landing page, live capture">
    <div class="story-copy">
      <div class="eyebrow">${c.eyebrow}</div>
      <h1 class="headline">${c.headline}</h1>
      <p class="sub">${c.sub}</p>
    </div>
    <div class="footer"><span><b>MORVARIZ</b> · DENTAL LAB OPERATING SYSTEM</span><span>${c.footer}</span></div>
  </div>`;
}

function productPost(c) {
  return `<div class="canvas post ${c.theme}">
    <div class="top"><div class="brand"><img src="${icon}" alt="">MORVARIZ</div><div class="issue">${c.issue}</div></div>
    <div style="margin-top:34px"><div class="eyebrow">${c.eyebrow}</div><h1 class="headline">${c.headline}</h1><p class="sub">${c.sub}</p></div>
    <div class="shot-card ${c.chart ? 'chart' : ''}"><img src="${c.image}" alt="${c.alt}"></div>
    <div class="meta"><span class="dot"></span><span>${c.meta}</span></div>
    <div class="footer"><span><b>MORVARIZ</b> · LIVE PRODUCT CAPTURE</span><span>${c.footer}</span></div>
  </div>`;
}

function metricPost(c) {
  return `<div class="canvas post ${c.theme}">
    <div class="top"><div class="brand"><img src="${icon}" alt="">MORVARIZ</div><div class="issue">${c.issue}</div></div>
    <div style="display:flex;align-items:flex-end;justify-content:space-between;gap:28px;margin-top:24px">
      <div><div class="eyebrow">${c.eyebrow}</div><h1 class="headline">${c.headline}</h1></div>
      <div class="metric">${c.metric}<small>${c.metricLabel}</small></div>
    </div>
    <p class="sub">${c.sub}</p>
    <div class="shot-card"><img src="${c.image}" alt="${c.alt}"></div>
    <div class="meta"><span class="dot"></span><span>${c.meta}</span></div>
    <div class="footer"><span><b>MORVARIZ</b> · LIVE PRODUCT CAPTURE</span><span>${c.footer}</span></div>
  </div>`;
}

function brandStory(c) {
  return `<div class="canvas story night">
    <div class="grid-mark"></div>
    <div class="top"><div class="brand"><img src="${icon}" alt="">MORVARIZ</div><div class="issue">${c.issue}</div></div>
    <img class="story-img" style="height:1080px;object-position:center 28%;margin-top:28px" src="${c.image}" alt="Morvariz 3D studio stage">
    <div class="story-copy"><div class="eyebrow">${c.eyebrow}</div><h1 class="headline">${c.headline}</h1><p class="sub">${c.sub}</p></div>
    <div class="swipe"><span>${c.footer}</span><b>${c.cta}</b></div>
  </div>`;
}

function productStory(c) {
  return `<div class="canvas story ${c.theme}">
    <div class="top"><div class="brand"><img src="${icon}" alt="">MORVARIZ</div><div class="issue">${c.issue}</div></div>
    <div style="margin-top:36px"><div class="eyebrow">${c.eyebrow}</div><h1 class="headline">${c.headline}</h1></div>
    ${c.metric ? `<div class="metric" style="margin-top:22px">${c.metric}<small>${c.metricLabel}</small></div>` : ''}
    <div class="shot-card ${c.chart ? 'chart' : ''}"><img src="${c.image}" alt="${c.alt}"></div>
    <p class="sub">${c.sub}</p>
    <div class="swipe"><span>${c.footer}</span><b>${c.cta}</b></div>
  </div>`;
}

const copy = {
  en: {
    posts: [
      {
        id: 'post-01-one-record',
        type: 'brand',
        theme: 'night',
        issue: 'BRAND / 01',
        eyebrow: 'THE OPERATING SYSTEM',
        headline: 'One record. Every step.',
        sub: 'Morvariz runs a dental case from intake to delivery on one auditable record — with production, QC, files, finance, inventory and clinic collaboration attached to the same case.',
        image: shot('derived/crop-landing-hero.png'),
        footer: 'morvariz.dental · product note 01',
        source: 'desktop-01-landing-hero.png',
        crop: 'x=0 y=0 w=1440 h=745',
      },
      {
        id: 'post-02-tooth-truth',
        type: 'product',
        theme: '',
        issue: 'CLINICAL / 02',
        eyebrow: 'CLINICAL CONTEXT',
        headline: 'The tooth is the unit of truth.',
        sub: 'The FDI chart is derived from the case’s own lines — not a decorative mockup. One record, one tooth, one history.',
        image: shot('derived/crop-chart-tight.png'),
        alt: 'FDI dental chart for case C-2026-0004',
        chart: true,
        meta: 'C-2026-0004 · DEMO-1004 · FDI chart · live capture 1440×1000',
        footer: 'case record · clinical context',
        source: 'desktop-10-case-dental-chart.png',
        crop: 'x=350 y=440 w=770 h=480',
      },
      {
        id: 'post-03-release-decision',
        type: 'metric',
        theme: 'teal',
        issue: 'QUALITY / 03',
        eyebrow: 'QUALITY RELEASE',
        headline: 'Release is a decision, not a checkbox.',
        sub: 'The release check is evaluated from live case, production, inspection, NCR, hold and CAPA facts. A warning stays visible; it is never hidden to make the screen look finished.',
        image: shot('derived/crop-quality-release-2.png'),
        alt: 'Quality release readiness table for C-2026-0005',
        metric: '7<small style="display:inline;font-size:44px;opacity:.7">/8</small>',
        metricLabel: 'checks evaluated',
        meta: 'C-2026-0005 · ReadyWithWarnings · one production warning retained',
        footer: 'quality release · live evidence',
        source: 'desktop-11-quality-release.png',
        crop: 'x=35 y=430 w=1085 h=360',
      },
      {
        id: 'post-04-whole-lab',
        type: 'product',
        theme: '',
        issue: 'OPERATIONS / 04',
        eyebrow: 'OPERATIONS',
        headline: 'See the whole lab, not a pile of tabs.',
        sub: 'Open work, waiting starts, blocked tasks, due-soon work and completed-in-period are counted from source tables. No vanity metrics, no invented utilisation.',
        image: shot('derived/crop-control-tower-tall.png'),
        alt: 'Production control tower metrics',
        meta: 'Control tower · live-source-tables · ct-metrics-v1',
        footer: 'operations · live source',
        source: 'desktop-14-control-tower.png',
        crop: 'x=35 y=205 w=1085 h=635',
      },
      {
        id: 'post-05-until-delivered',
        type: 'product',
        theme: '',
        issue: 'DELIVERY / 05',
        eyebrow: 'DELIVERY',
        headline: 'A case is not done until it is delivered.',
        sub: 'Dispatch is a separate, explicit lifecycle: draft → ready → in transit → delivered. A manual courier and a real tracking reference are recorded on the same case.',
        image: shot('derived/crop-shipments-tall.png'),
        alt: 'Shipment lifecycle card for SHP-2026-0001',
        meta: 'SHP-2026-0001 · C-2026-0005 · TRK-DEMO-1',
        footer: 'delivery · live evidence',
        source: 'desktop-16-shipments.png',
        crop: 'x=35 y=190 w=1085 h=530',
      },
    ],
    stories: [
      {
        id: 'story-01-operating-system',
        type: 'brand',
        theme: 'night',
        issue: 'STORY / 01',
        eyebrow: 'THE OPERATING SYSTEM',
        headline: 'The operating system for the modern dental lab.',
        sub: 'One auditable case record. Production, QC, files, finance and clinic collaboration attached to it.',
        image: shot('derived/crop-mobile-landing-hero.png'),
        footer: 'Morvariz · dental lab OS',
        cta: 'SEE THE CASE RECORD →',
        source: 'mobile-02-landing-studio.png',
        crop: 'x=0 y=110 w=780 h=770',
      },
      {
        id: 'story-02-seven-checks',
        type: 'product',
        theme: '',
        issue: 'STORY / 02',
        eyebrow: 'QUALITY RELEASE',
        headline: 'Seven checks before release.',
        sub: 'Case identity, production, final inspection, independent review, NCRs, holds and CAPA. The warning stays on the record.',
        image: shot('derived/crop-mobile-quality-summary.png'),
        alt: 'Mobile quality release summary',
        metric: '7<small style="display:inline;font-size:30px;opacity:.55">/8</small>',
        metricLabel: 'checks evaluated · 1 warning',
        footer: 'C-2026-0005 · live capture',
        cta: 'SWIPE UP →',
        source: 'mobile-10-quality-release.png',
        crop: 'x=0 y=1160 w=780 h=340',
      },
      {
        id: 'story-03-tooth',
        type: 'product',
        theme: '',
        issue: 'STORY / 03',
        eyebrow: 'CLINICAL CONTEXT',
        headline: 'Every case starts with a tooth.',
        sub: 'FDI chart, tooth-linked case lines, shade and material in one clinical record. The anatomy is fixed; the interface respects RTL.',
        image: shot('derived/crop-chart.png'),
        alt: 'FDI dental chart close-up',
        chart: true,
        footer: 'C-2026-0004 · DEMO-1004',
        cta: 'EXPLORE THE RECORD →',
        source: 'desktop-10-case-dental-chart.png',
        crop: 'x=350 y=415 w=770 h=505',
      },
    ],
  },
  fa: {
    posts: [
      {
        id: 'post-01-one-record',
        type: 'brand',
        theme: 'night',
        issue: 'BRAND / 01',
        eyebrow: 'سیستم‌عامل لابراتوار',
        headline: 'یک پرونده. تمام مسیر.',
        sub: 'Morvariz پرونده‌ی دندان‌پزشکی را از پذیرش تا تحویل روی یک رکورد قابل‌حسابرسی نگه می‌دارد؛ تولید، کیفیت، فایل‌ها، مالی، انبار و همکاری کلینیک روی همان پرونده می‌نشینند.',
        image: shot('derived/crop-landing-hero.png'),
        footer: 'morvariz.dental · یادداشت محصول ۰۱',
        source: 'desktop-01-landing-hero.png',
        crop: 'x=0 y=0 w=1440 h=745',
      },
      {
        id: 'post-02-tooth-truth',
        type: 'product',
        theme: '',
        issue: 'CLINICAL / 02',
        eyebrow: 'زمینه بالینی',
        headline: 'هر پرونده از دندان شروع می‌شود.',
        sub: 'نمودار FDI از اقلام واقعی همان پرونده ساخته می‌شود؛ نه از یک تصویر تزئینی. یک پرونده، یک دندان، یک تاریخچه.',
        image: shot('derived/crop-chart-tight.png'),
        alt: 'نمودار دندانی FDI برای پرونده C-2026-0004',
        chart: true,
        meta: 'C-2026-0004 · DEMO-1004 · نمودار FDI · تصویر واقعی ۱۴۴۰×۱۰۰۰',
        footer: 'پرونده · زمینه بالینی',
        source: 'desktop-10-case-dental-chart.png',
        crop: 'x=350 y=440 w=770 h=480',
      },
      {
        id: 'post-03-release-decision',
        type: 'metric',
        theme: 'teal',
        issue: 'QUALITY / 03',
        eyebrow: 'ترخیص کیفیت',
        headline: 'ترخیص، یک تصمیم است؛ نه یک تیک.',
        sub: 'آمادگی ترخیص از واقعیت‌های زندهٔ پرونده، تولید، بازرسی، مغایرت، توقیف و CAPA ارزیابی می‌شود. هشدار باقی می‌ماند و برای زیباتر شدن صفحه پنهان نمی‌شود.',
        image: shot('derived/crop-mobile-quality-summary.png'),
        alt: 'خلاصه آمادگی ترخیص کیفیت برای C-2026-0005',
        metric: '۷<small style="display:inline;font-size:44px;opacity:.7">/۸</small>',
        metricLabel: 'بررسی ارزیابی‌شده',
        meta: 'C-2026-0005 · آماده با هشدار · یک هشدار تولید حفظ شده',
        footer: 'ترخیص کیفیت · شواهد زنده',
        source: 'mobile-10-quality-release.png',
        crop: 'x=0 y=1160 w=780 h=340',
      },
      {
        id: 'post-04-whole-lab',
        type: 'product',
        theme: '',
        issue: 'OPERATIONS / 04',
        eyebrow: 'عملیات',
        headline: 'کل لابراتوار را ببین، نه چند تب باز.',
        sub: 'کار باز، در انتظار شروع، مسدود، نزدیک سررسید و تکمیل‌شده در بازه، از جدول‌های مرجع شمرده می‌شوند. عدد نمایشی و بهره‌وری ساختگی نداریم.',
        image: shot('derived/crop-control-tower-tall.png'),
        alt: 'شاخص‌های برج کنترل تولید',
        meta: 'برج کنترل تولید · جدول‌های مرجع زنده · ct-metrics-v1',
        footer: 'عملیات · منبع زنده',
        source: 'desktop-14-control-tower.png',
        crop: 'x=35 y=205 w=1085 h=635',
      },
      {
        id: 'post-05-until-delivered',
        type: 'product',
        theme: '',
        issue: 'DELIVERY / 05',
        eyebrow: 'تحویل',
        headline: 'پرونده تا تحویل نشود، تمام نشده است.',
        sub: 'ارسال یک چرخهٔ صریح و جداگانه است: پیش‌نویس ← آماده ← در مسیر ← تحویل‌شده. پست دستی و کد پیگیری واقعی روی همان پرونده ثبت می‌شوند.',
        image: shot('derived/crop-shipments-tall.png'),
        alt: 'کارت چرخه ارسال SHP-2026-0001',
        meta: 'SHP-2026-0001 · C-2026-0005 · TRK-DEMO-1',
        footer: 'تحویل · شواهد زنده',
        source: 'desktop-16-shipments.png',
        crop: 'x=35 y=190 w=1085 h=530',
      },
    ],
    stories: [
      {
        id: 'story-01-operating-system',
        type: 'brand',
        theme: 'night',
        issue: 'STORY / 01',
        eyebrow: 'سیستم‌عامل لابراتوار',
        headline: 'سیستم‌عامل لابراتوار دندان‌سازی مدرن.',
        sub: 'یک پروندهٔ قابل‌حسابرسی. تولید، کیفیت، فایل‌ها، مالی و همکاری کلینیک روی همان پرونده.',
        image: shot('derived/crop-mobile-landing-hero.png'),
        footer: 'Morvariz · سیستم‌عامل لابراتوار',
        cta: 'دیدن پرونده ←',
        source: 'mobile-02-landing-studio.png',
        crop: 'x=0 y=110 w=780 h=770',
      },
      {
        id: 'story-02-seven-checks',
        type: 'product',
        theme: '',
        issue: 'STORY / 02',
        eyebrow: 'ترخیص کیفیت',
        headline: 'هفت بررسی پیش از ترخیص.',
        sub: 'هویت پرونده، تولید، بازرسی نهایی، بازبینی مستقل، مغایرت‌ها، توقیف‌ها و CAPA. هشدار روی رکورد می‌ماند.',
        image: shot('derived/crop-mobile-quality-summary.png'),
        alt: 'خلاصه ترخیص کیفیت در موبایل',
        metric: '۷<small style="display:inline;font-size:30px;opacity:.55">/۸</small>',
        metricLabel: 'بررسی · ۱ هشدار',
        footer: 'C-2026-0005 · تصویر واقعی',
        cta: 'سوایپ به بالا ←',
        source: 'mobile-10-quality-release.png',
        crop: 'x=0 y=1160 w=780 h=340',
      },
      {
        id: 'story-03-tooth',
        type: 'product',
        theme: '',
        issue: 'STORY / 03',
        eyebrow: 'زمینه بالینی',
        headline: 'هر پرونده از دندان شروع می‌شود.',
        sub: 'نمودار FDI، اقلام متصل به دندان، رنگ و متریال در یک رکورد بالینی. آناتومی ثابت است؛ رابط با RTL هماهنگ می‌شود.',
        image: shot('derived/crop-chart.png'),
        alt: 'نمودار دندانی FDI',
        chart: true,
        footer: 'C-2026-0004 · DEMO-1004',
        cta: 'دیدن رکورد ←',
        source: 'desktop-10-case-dental-chart.png',
        crop: 'x=350 y=415 w=770 h=505',
      },
    ],
  },
};

function htmlFor(lang, item, kind) {
  const fa = lang === 'fa';
  const body =
    kind === 'post'
      ? item.type === 'brand'
        ? brandPost(item)
        : item.type === 'metric'
          ? metricPost(item)
          : productPost(item)
      : item.type === 'brand'
        ? brandStory(item)
        : productStory(item);
  return `<!doctype html><html lang="${lang}" dir="${fa ? 'rtl' : 'ltr'}"><head><meta charset="utf-8"><title>${item.id}</title><style>${baseCss(lang)}</style></head><body>${body}</body></html>`;
}

async function render(page, lang, item, kind, outFile) {
  const html = htmlFor(lang, item, kind);
  const htmlFile = path.join(GENERATED, `${lang}-${item.id}.html`);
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
  await page.screenshot({ path: outFile, animations: 'disabled' });
  const bytes = fs.statSync(outFile).size;
  MANIFEST.push({
    id: `${lang}-${item.id}`,
    kind,
    lang,
    file: path.relative(ROOT, outFile).replaceAll('\\', '/'),
    bytes,
    sourceScreenshot: item.source,
    crop: item.crop ?? null,
    headline: item.headline,
    generatedFrom: 'artifacts/instagram/scripts/compose.cjs',
  });
  console.log(`${kind} ${lang} ${item.id} -> ${path.relative(ROOT, outFile)}`);
}

(async () => {
  const browser = await chromium.launch({
    channel: 'chrome',
    headless: true,
    args: ['--allow-file-access-from-files'],
  });
  const page = await browser.newPage({ viewport: { width: 1080, height: 1350 }, deviceScaleFactor: 1 });
  try {
    for (const lang of ['en', 'fa']) {
      for (const item of copy[lang].posts) {
        const dir = lang === 'fa' ? path.join(POSTS, 'fa') : POSTS;
        await render(page, lang, item, 'post', path.join(dir, `${item.id}.png`));
      }
    }
    await page.setViewportSize({ width: 1080, height: 1920 });
    for (const lang of ['en', 'fa']) {
      for (const item of copy[lang].stories) {
        const dir = lang === 'fa' ? path.join(STORIES, 'fa') : STORIES;
        await render(page, lang, item, 'story', path.join(dir, `${item.id}.png`));
      }
    }
    fs.writeFileSync(path.join(REPORT, 'composed-assets.json'), JSON.stringify({
      generatedAt: new Date().toISOString(),
      canvas: { post: '1080x1350', story: '1080x1920' },
      assets: MANIFEST,
    }, null, 2));
  } finally {
    await browser.close();
  }
})();
