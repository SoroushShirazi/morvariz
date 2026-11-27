// Multilingual high-quality screenshot tour of the running Demo stack.
// Usage (Demo stack up on :5390):
//   node scripts/capture-tour.mjs                 # all four locales
//   CAPTURE_LANGS=fa,en node scripts/capture-tour.mjs
// Env: CAPTURE_WEB_URL, CAPTURE_OUT, CAPTURE_LANGS, CASE_ID, CHART_CASE_ID.
import { chromium } from '@playwright/test';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';

const WEB = process.env.CAPTURE_WEB_URL ?? 'http://127.0.0.1:5390';
const OUT = path.resolve(process.env.CAPTURE_OUT ?? path.join(import.meta.dirname, '..', '..', 'artifacts', 'screenshots'));
const LANGS = (process.env.CAPTURE_LANGS ?? 'fa,en,ar,de').split(',').map((s) => s.trim()).filter(Boolean);
const creds = JSON.parse(await readFile(path.join(os.tmpdir(), 'demo-credentials.json'), 'utf8'));
const orgId = creds.orgId;

const LANG_META = {
  fa: { locale: 'fa-IR', name: 'فارسی', dir: 'rtl' },
  en: { locale: 'en-US', name: 'English', dir: 'ltr' },
  ar: { locale: 'ar-SA', name: 'العربية', dir: 'rtl' },
  de: { locale: 'de-DE', name: 'Deutsch', dir: 'ltr' },
};

const stamp = new Date().toISOString().slice(0, 10);
const root = path.join(OUT, stamp);
await mkdir(root, { recursive: true });

const ROUTES = [
  { slug: 'landing', path: '/welcome', title: 'Landing', desc: 'Public marketing home' },
  { slug: 'login', path: '/login', title: 'Sign in', desc: 'Authentication' },
  { slug: 'home', path: `/org/${orgId}`, title: 'Dashboard', desc: 'Workspace home' },
  { slug: 'cases', path: `/org/${orgId}/cases`, title: 'Cases', desc: 'Case list' },
  { slug: 'case-detail', path: 'CASE', title: 'Case detail', desc: 'Single case record' },
  { slug: 'case-chart', path: 'CHART', title: 'Dental chart', desc: 'Odontogram' },
  { slug: 'queue', path: `/org/${orgId}/queue`, title: 'Queue', desc: 'Production queue' },
  { slug: 'production', path: `/org/${orgId}/production`, title: 'Production', desc: 'Work orders' },
  { slug: 'control-tower', path: `/org/${orgId}/control-tower`, title: 'Control tower', desc: 'Live production oversight' },
  { slug: 'scheduling', path: `/org/${orgId}/scheduling`, title: 'Scheduling', desc: 'Capacity planning' },
  { slug: 'studio', path: `/org/${orgId}/studio`, title: 'Digital studio', desc: '3D design workspace' },
  { slug: 'finance', path: `/org/${orgId}/finance`, title: 'Finance', desc: 'Invoices and ledger' },
  { slug: 'inventory', path: `/org/${orgId}/inventory`, title: 'Inventory', desc: 'Stock and receipts' },
  { slug: 'equipment', path: `/org/${orgId}/equipment-center`, title: 'Equipment', desc: 'Machine health' },
  { slug: 'quality', path: `/org/${orgId}/quality-center?tab=inspections`, title: 'Quality', desc: 'QC inspections' },
  { slug: 'release', path: `/org/${orgId}/release`, title: 'Release & support', desc: 'Version and changelog' },
  { slug: 'reports', path: `/org/${orgId}/reports`, title: 'Reports', desc: 'Operational reporting' },
  { slug: 'analytics', path: `/org/${orgId}/analytics`, title: 'Analytics', desc: 'Business intelligence' },
  { slug: 'executive', path: `/org/${orgId}/overview/executive`, title: 'Executive view', desc: 'Leadership overview' },
  { slug: 'catalog', path: `/org/${orgId}/catalog`, title: 'Catalog', desc: 'Products and pricing' },
  { slug: 'clinics', path: `/org/${orgId}/clinics`, title: 'Clinics', desc: 'Customer accounts' },
  { slug: 'members', path: `/org/${orgId}/members`, title: 'Members', desc: 'Team and roles' },
];

function prefsFor(lang) {
  return `(() => {
    localStorage.setItem('dl.lang', '${lang}');
    localStorage.setItem('dl.theme', 'light');
    localStorage.setItem('dl.accent', 'blue');
    localStorage.setItem('dl.density', 'standard');
    localStorage.setItem('dl.academy', JSON.stringify({
      v: 2, completed: {}, activeJourney: null, lastLesson: {},
      dismissed: ['home-hint'], activeTour: null, visitedRoutes: []
    }));
  })();`;
}

async function login(page) {
  await page.goto(`${WEB}/login`);
  await page.locator('form input[autocomplete="username"]').fill(creds.ownerEmail);
  await page.locator('form input[type="password"]').fill(creds.ownerPassword);
  await page
    .locator('form', { has: page.locator('input[type="password"]') })
    .locator('button[type="submit"]')
    .click({ force: true });
  await page.waitForURL(/\/(org|orgs\/new|gate|portal)/, { timeout: 30000 });
  await page.waitForTimeout(1200);
}

async function settle(page) {
  await page.waitForLoadState('load').catch(() => {});
  await page
    .waitForFunction(() => !document.body.innerText.includes('در حال بارگذاری'), null, { timeout: 20000 })
    .catch(() => {});
  // Wait out skeleton placeholders and busy regions so a shot never shows a
  // loading shell (e.g. members/analytics fetching their first payload).
  await page
    .waitForFunction(
      () =>
        document.querySelectorAll('[class*="animate-pulse"]').length === 0 &&
        document.querySelectorAll('[aria-busy="true"]').length === 0,
      null,
      { timeout: 20000 },
    )
    .catch(() => {});
  await page.evaluate(() => (document.fonts ? document.fonts.ready : Promise.resolve())).catch(() => {});
  await page.waitForTimeout(2200);
  await page.addStyleTag({
    content: '*,*::before,*::after{animation-duration:0s!important;animation-delay:0s!important;transition-duration:0s!important}',
  }).catch(() => {});
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.waitForTimeout(300);
}

function caseIds() {
  return {
    caseId: process.env.CASE_ID ?? '4d6590eb-f788-4679-b3c2-08df4987a781',
    chartCaseId: process.env.CHART_CASE_ID ?? '9551b28f-cf16-4856-b3c1-08df4987a781',
  };
}

async function capture(context, dir, label, langMeta) {
  const page = await context.newPage();
  const errors = [];
  page.on('console', (m) => {
    if (m.type() === 'error') errors.push(m.text().slice(0, 200));
  });
  page.on('pageerror', (e) => errors.push(`pageerror: ${e.message.slice(0, 200)}`));

  const manifest = [];
  const publicRoutes = ROUTES.filter((r) => r.slug === 'landing' || r.slug === 'login');
  const appRoutes = ROUTES.filter((r) => !publicRoutes.includes(r));
  const { caseId, chartCaseId } = caseIds();

  const shoot = async (route, url) => {
    const file = path.join(dir, `${route.slug}.png`);
    try {
      await page.goto(`${WEB}${url}`, { waitUntil: 'load', timeout: 45000 });
      await settle(page);
      if (route.slug === 'studio') {
        const empty = page.locator('[data-testid="studio-empty"]').first();
        if (await empty.count()) {
          await empty.scrollIntoViewIfNeeded().catch(() => {});
          await page.waitForTimeout(600);
        }
      }
      await page.screenshot({ path: file, animations: 'disabled', caret: 'hide' });
      const text = await page.locator('body').innerText();
      manifest.push({ ...route, url, file, chars: text.length });
      console.log(`[${label}] ${route.slug} -> ${text.length} chars`);
    } catch (e) {
      manifest.push({ ...route, url, file, error: e.message.slice(0, 300) });
      console.log(`[${label}] ${route.slug} FAILED: ${e.message.slice(0, 160)}`);
    }
  };

  for (const route of publicRoutes) await shoot(route, route.path);
  await login(page);
  for (const route of appRoutes) {
    let url = route.path;
    if (url === 'CASE') url = `/org/${orgId}/cases/${caseId}`;
    else if (url === 'CHART') url = `/org/${orgId}/cases/${chartCaseId}/chart`;
    await shoot(route, url);
  }

  const consoleErrors = [...new Set(errors)].slice(0, 40);
  await page.close();
  return { lang: langMeta, manifest, consoleErrors };
}

const browser = await chromium.launch({
  channel: 'chrome',
  headless: true,
  args: ['--enable-unsafe-swiftshader', '--force-color-profile=srgb'],
});

const all = {};
for (const lang of LANGS) {
  const meta = LANG_META[lang];
  if (!meta) continue;
  const langRoot = path.join(root, lang);
  await mkdir(path.join(langRoot, 'desktop'), { recursive: true });
  await mkdir(path.join(langRoot, 'mobile'), { recursive: true });

  console.log(`\n=== ${lang.toUpperCase()} (${meta.locale}) desktop ===`);
  const desktop = await browser.newContext({
    viewport: { width: 1440, height: 900 },
    deviceScaleFactor: 2,
    locale: meta.locale,
    colorScheme: 'light',
    reducedMotion: 'reduce',
    timezoneId: lang === 'fa' ? 'Asia/Tehran' : 'Europe/Berlin',
  });
  await desktop.addInitScript(prefsFor(lang));
  all[lang] = { meta, desktop: await capture(desktop, path.join(langRoot, 'desktop'), `${lang}/desktop`, meta) };
  await desktop.close();

  console.log(`\n=== ${lang.toUpperCase()} mobile ===`);
  const mobile = await browser.newContext({
    viewport: { width: 390, height: 844 },
    deviceScaleFactor: 3,
    isMobile: true,
    hasTouch: true,
    locale: meta.locale,
    colorScheme: 'light',
    reducedMotion: 'reduce',
    timezoneId: lang === 'fa' ? 'Asia/Tehran' : 'Europe/Berlin',
    userAgent:
      'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36',
  });
  await mobile.addInitScript(prefsFor(lang));
  all[lang] = {
    ...all[lang],
    mobile: await capture(mobile, path.join(langRoot, 'mobile'), `${lang}/mobile`, meta),
  };
  await mobile.close();
}

await browser.close();

const summary = {
  capturedAt: new Date().toISOString(),
  web: WEB,
  orgId,
  languages: Object.fromEntries(
    Object.entries(all).map(([lang, v]) => [
      lang,
      {
        name: v.meta.name,
        dir: v.meta.dir,
        desktop: v.desktop.manifest,
        mobile: v.mobile.manifest,
        consoleErrors: { desktop: v.desktop.consoleErrors, mobile: v.mobile.consoleErrors },
      },
    ]),
  ),
};
await writeFile(path.join(root, 'manifest.json'), JSON.stringify(summary, null, 2), 'utf8');

function cards(lang, kind, entries, titleFallback) {
  return entries
    .map((e) => {
      const rel = `${lang}/${kind}/${path.basename(e.file)}`;
      const label = titleFallback?.[e.slug] ?? e.title;
      return `<figure><a href="${rel}" target="_blank"><img loading="lazy" src="${rel}" alt="${label} — ${e.desc}"></a>
        <figcaption><strong>${label}</strong><span>${e.desc}</span><code>${e.url}</code>${e.error ? `<em>capture error: ${e.error}</em>` : ''}</figcaption></figure>`;
    })
    .join('\n');
}

const ui = {
  fa: { desktop: 'دسکتاپ', mobile: 'موبایل', note: 'رابط فارسی (RTL)' },
  en: { desktop: 'Desktop', mobile: 'Mobile', note: 'English UI' },
  ar: { desktop: 'سطح المكتب', mobile: 'الجوال', note: 'واجهة عربية (RTL)' },
  de: { desktop: 'Desktop', mobile: 'Mobil', note: 'Deutsche Oberfläche' },
};

const sections = Object.entries(all)
  .map(([lang, v]) => {
    const t = ui[lang] ?? ui.en;
    return `<section id="${lang}">
      <h2>${v.meta.name} — ${t.note}</h2>
      <h3>${t.desktop} · 1440×900 @2x</h3>
      <div class="grid">${cards(lang, 'desktop', v.desktop.manifest)}</div>
      <h3>${t.mobile} · 390×844 @3x</h3>
      <div class="grid">${cards(lang, 'mobile', v.mobile.manifest)}</div>
    </section>`;
  })
  .join('\n');

const nav = Object.entries(all)
  .map(([lang, v]) => `<a href="#${lang}">${v.meta.name}</a>`)
  .join(' · ');

const html = `<!doctype html>
<html lang="fa" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Morvariz — Screenshot tour ${stamp}</title>
<style>
  :root { --bg:#f5f7fa; --ink:#0f1e2e; --muted:#5b6b7c; --line:#dbe3ec; --card:#fff; }
  * { box-sizing: border-box; }
  body { margin:0; background:var(--bg); color:var(--ink); font-family: "Segoe UI", Tahoma, system-ui, sans-serif; }
  header { padding:40px clamp(16px,4vw,56px) 8px; }
  h1 { font-size: clamp(1.4rem, 3vw, 2.2rem); margin:0 0 8px; }
  header p { margin:0 0 10px; color:var(--muted); }
  header nav { font-weight:600; display:flex; gap:10px; flex-wrap:wrap; }
  header nav a { color:#1f6feb; text-decoration:none; }
  section { padding-top: 8px; }
  h2 { padding: 28px clamp(16px,4vw,56px) 0; font-size:1.15rem; margin:0; }
  h3 { padding: 12px clamp(16px,4vw,56px) 0; font-size:.9rem; color:var(--muted); font-weight:600; margin:0; }
  .grid { display:grid; gap:20px; padding:16px clamp(16px,4vw,56px) 24px;
          grid-template-columns: repeat(auto-fill, minmax(320px, 1fr)); }
  figure { margin:0; background:var(--card); border:1px solid var(--line); border-radius:14px; overflow:hidden;
           box-shadow:0 8px 24px -18px rgba(15,30,46,.45); }
  figure img { display:block; width:100%; height:auto; background:#fff; }
  figcaption { padding:12px 14px; display:flex; flex-direction:column; gap:2px; }
  figcaption span { color:var(--muted); font-size:.85rem; }
  figcaption code { direction:ltr; text-align:left; font-size:.72rem; color:#6b7c8f; word-break:break-all; }
  figcaption em { color:#b42318; font-size:.75rem; font-style:normal; }
  @media (max-width:600px){ .grid{ grid-template-columns:1fr; } }
</style>
</head>
<body>
<header>
  <h1>Morvariz — Screenshot tour ${stamp}</h1>
  <p>${Object.keys(all).length} locales · desktop 1440×900 @2x · mobile 390×844 @3x · real demo data</p>
  <nav>${nav}</nav>
</header>
${sections}
</body>
</html>`;

await writeFile(path.join(root, 'index.html'), html, 'utf8');
console.log(`\nDONE: ${root}`);
