// Rebuilds the combined multilingual gallery from the per-language folders.
// Usage: node frontend/scripts/build-gallery.mjs [date]
import { readdir, stat, writeFile } from 'node:fs/promises';
import path from 'node:path';

const OUT = path.resolve(import.meta.dirname, '..', '..', 'artifacts', 'screenshots');
const dateArg = process.argv[2];
const root = path.join(OUT, dateArg ?? (await readdir(OUT)).filter((d) => /^\d{4}-\d{2}-\d{2}$/.test(d)).sort().pop());

const ROUTES = [
  ['landing', 'Landing', 'Public marketing home'],
  ['login', 'Sign in', 'Authentication'],
  ['home', 'Dashboard', 'Workspace home'],
  ['cases', 'Cases', 'Case list'],
  ['case-detail', 'Case detail', 'Single case record'],
  ['case-chart', 'Dental chart', 'Odontogram'],
  ['queue', 'Queue', 'Production queue'],
  ['production', 'Production', 'Work orders'],
  ['control-tower', 'Control tower', 'Live production oversight'],
  ['scheduling', 'Scheduling', 'Capacity planning'],
  ['studio', 'Digital studio', '3D design workspace'],
  ['finance', 'Finance', 'Invoices and ledger'],
  ['inventory', 'Inventory', 'Stock and receipts'],
  ['equipment', 'Equipment', 'Machine health'],
  ['quality', 'Quality', 'QC inspections'],
  ['release', 'Release & support', 'Version and changelog'],
  ['reports', 'Reports', 'Operational reporting'],
  ['analytics', 'Analytics', 'Business intelligence'],
  ['executive', 'Executive view', 'Leadership overview'],
  ['catalog', 'Catalog', 'Products and pricing'],
  ['clinics', 'Clinics', 'Customer accounts'],
  ['members', 'Members', 'Team and roles'],
];

const UI = {
  fa: { name: 'فارسی', note: 'رابط فارسی (RTL)', desktop: 'دسکتاپ', mobile: 'موبایل', title: 'تور تصویری' },
  en: { name: 'English', note: 'English UI', desktop: 'Desktop', mobile: 'Mobile', title: 'Screenshot tour' },
  ar: { name: 'العربية', note: 'واجهة عربية (RTL)', desktop: 'سطح المكتب', mobile: 'الجوال', title: 'جولة مصوّرة' },
  de: { name: 'Deutsch', note: 'Deutsche Oberfläche', desktop: 'Desktop', mobile: 'Mobil', title: 'Screenshot-Tour' },
};

const ORDER = ['fa', 'en', 'ar', 'de'];
const langs = (await readdir(root, { withFileTypes: true }))
  .filter((d) => d.isDirectory() && ORDER.includes(d.name))
  .map((d) => d.name)
  .sort((a, b) => ORDER.indexOf(a) - ORDER.indexOf(b));

const manifest = { generatedAt: new Date().toISOString(), date: path.basename(root), languages: {} };

function section(lang, kind) {
  const ui = UI[lang] ?? UI.en;
  const cards = [];
  for (const [slug, title, desc] of ROUTES) {
    const rel = `${lang}/${kind}/${slug}.png`;
    cards.push({ slug, title, desc, rel });
  }
  return { ui, cards };
}

async function exists(p) {
  try {
    const s = await stat(p);
    return s.size;
  } catch {
    return 0;
  }
}

const blocks = [];
for (const lang of langs) {
  const ui = UI[lang] ?? UI.en;
  manifest.languages[lang] = { name: ui.name, desktop: [], mobile: [] };
  for (const kind of ['desktop', 'mobile']) {
    const { cards } = section(lang, kind);
    const withSize = await Promise.all(
      cards.map(async (c) => ({ ...c, bytes: await exists(path.join(root, c.rel)) })),
    );
    manifest.languages[lang][kind] = withSize.map(({ bytes, ...rest }) => ({ ...rest, bytes }));
    const html = withSize
      .map(
        (c) =>
          `<figure><a href="${c.rel}" target="_blank"><img loading="lazy" src="${c.rel}" alt="${c.title} — ${c.desc}"></a>
      <figcaption><strong>${c.title}</strong><span>${c.desc}</span><code>${c.rel}</code></figcaption></figure>`,
      )
      .join('\n');
    blocks.push({ lang, ui, kind, html });
  }
}

await writeFile(path.join(root, 'manifest.json'), JSON.stringify(manifest, null, 2), 'utf8');

const sections = langs
  .map((lang) => {
    const ui = UI[lang] ?? UI.en;
    return `<section id="${lang}">
  <h2>${ui.name} — ${ui.note}</h2>
  ${blocks
    .filter((b) => b.lang === lang)
    .map(
      (b) => `<h3>${b.kind === 'desktop' ? ui.desktop : ui.mobile} · ${b.kind === 'desktop' ? '1440×900 @2x' : '390×844 @3x'}</h3>
  <div class="grid">${b.html}</div>`,
    )
    .join('\n')}
</section>`;
  })
  .join('\n');

const nav = langs.map((l) => `<a href="#${l}">${(UI[l] ?? UI.en).name}</a>`).join('<span>·</span>');

const html = `<!doctype html>
<html lang="fa" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Morvariz — ${(UI[langs[0]] ?? UI.en).title} ${path.basename(root)}</title>
<style>
  :root { --bg:#f5f7fa; --ink:#0f1e2e; --muted:#5b6b7c; --line:#dbe3ec; --card:#fff; }
  * { box-sizing: border-box; }
  body { margin:0; background:var(--bg); color:var(--ink); font-family:"Segoe UI",Tahoma,system-ui,sans-serif; }
  header { padding:40px clamp(16px,4vw,56px) 8px; }
  h1 { font-size:clamp(1.4rem,3vw,2.2rem); margin:0 0 8px; }
  header p { margin:0 0 10px; color:var(--muted); }
  header nav { display:flex; gap:10px; flex-wrap:wrap; font-weight:600; }
  header nav a { color:#1f6feb; text-decoration:none; }
  h2 { padding:30px clamp(16px,4vw,56px) 0; font-size:1.15rem; margin:0; }
  h3 { padding:12px clamp(16px,4vw,56px) 0; font-size:.9rem; color:var(--muted); font-weight:600; margin:0; }
  .grid { display:grid; gap:20px; padding:16px clamp(16px,4vw,56px) 24px; grid-template-columns:repeat(auto-fill,minmax(320px,1fr)); }
  figure { margin:0; background:var(--card); border:1px solid var(--line); border-radius:14px; overflow:hidden; box-shadow:0 8px 24px -18px rgba(15,30,46,.45); }
  figure img { display:block; width:100%; height:auto; background:#fff; }
  figcaption { padding:12px 14px; display:flex; flex-direction:column; gap:2px; }
  figcaption span { color:var(--muted); font-size:.85rem; }
  figcaption code { direction:ltr; text-align:left; font-size:.72rem; color:#6b7c8f; word-break:break-all; }
  @media (max-width:600px){ .grid{ grid-template-columns:1fr; } }
</style>
</head>
<body>
<header>
  <h1>Morvariz — ${path.basename(root)}</h1>
  <p>${langs.length} locales · desktop 1440×900 @2x · mobile 390×844 @3x · real demo data</p>
  <nav>${nav}</nav>
</header>
${sections}
</body>
</html>`;

await writeFile(path.join(root, 'index.html'), html, 'utf8');
console.log(`Gallery rebuilt: ${path.join(root, 'index.html')} (${langs.join(', ')})`);
