// Builds a review board (marketing/content/preview.html) from the markdown pack.
// Usage: node marketing/content/preview.mjs
import { readdir, readFile, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const DIR = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(DIR, '..', '..');
const SHOTS = path.join(ROOT, 'artifacts', 'screenshots', '2026-11-24');

const files = (await readdir(DIR)).filter((f) => f.endsWith('.md') && f !== 'README.md').sort();

const META = {
  fa: { label: 'فارسی', dir: 'rtl' },
  en: { label: 'English', dir: 'ltr' },
  ar: { label: 'العربية', dir: 'rtl' },
  de: { label: 'Deutsch', dir: 'ltr' },
};

function parse(text) {
  const blocks = text.split(/^###\s+/m).slice(1);
  return blocks.map((block) => {
    const [head, ...rest] = block.split('\n');
    const body = rest.join('\n');
    const field = (name) => {
      const re = new RegExp(`\\*\\*${name}:\\*\\*\\s*([\\s\\S]*?)(?=\\n\\*\\*|\\n###|$)`);
      const m = re.exec(body);
      return m ? m[1].trim() : '';
    };
    return {
      title: head.replace(/^\d+\s*[—-]\s*/, '').trim(),
      id: /^\d+/.exec(head)?.[0] ?? '',
      lang: field('Lang').slice(0, 2) || '',
      channel: field('Channel'),
      format: field('Format'),
      screen: field('Screen'),
      screens: field('Screens'),
      hook: field('Hook'),
      body: field('Body') || field('Caption'),
      slides: field('Slides/Shots'),
      cta: field('CTA'),
      tags: field('Hashtags'),
      alt: field('Alt text'),
    };
  });
}

const groups = [];
for (const file of files) {
  const text = await readFile(path.join(DIR, file), 'utf8');
  const items = parse(text);
  if (!items.length) continue;
  const lang = (/^(fa|en|ar|de)/.exec(file)?.[0]) ?? items[0].lang ?? 'en';
  groups.push({ file, lang, items });
}

const slugOf = (s) => {
  const m = /(landing|login|home|cases|case-detail|case-chart|queue|production|control-tower|scheduling|studio|finance|inventory|equipment|quality|release|reports|analytics|executive|catalog|clinics|members)/.exec(s);
  return m?.[1] ?? '';
};
const kindOf = (s) => (/mobile/i.test(s) ? 'mobile' : 'desktop');

const sections = groups
  .map(({ file, lang, items }) => {
    const meta = META[lang] ?? META.en;
    const cards = items
      .map((it) => {
        const slug = slugOf(it.screen || it.screens);
        const rel = slug ? `../../artifacts/screenshots/2026-11-24/${lang}/${kindOf(it.screen || it.screens)}/${slug}.png` : '';
        return `<article class="entry" dir="${meta.dir}">
  <header><span class="id">${it.id}</span><strong>${escapeHtml(it.title)}</strong><span class="pill">${escapeHtml(it.format || it.channel)}</span></header>
  ${rel ? `<a class="shot" href="${rel}" target="_blank"><img loading="lazy" src="${rel}" alt="${escapeHtml(it.alt || it.title)}"></a>` : ''}
  <p class="hook">${escapeHtml(it.hook)}</p>
  <p class="body">${escapeHtml(it.body).replace(/\n/g, '<br>')}</p>
  ${it.slides ? `<pre class="slides">${escapeHtml(it.slides)}</pre>` : ''}
  <footer><span>${escapeHtml(it.cta)}</span><code>${escapeHtml(it.tags)}</code></footer>
</article>`;
      })
      .join('\n');
    return `<section id="${escapeHtml(file.replace(/\.md$/, ''))}" dir="${meta.dir}">
  <h2>${escapeHtml(file)} <small>${items.length} entries · ${meta.label}</small></h2>
  <div class="grid">${cards}</div>
</section>`;
  })
  .join('\n');

const nav = groups
  .map((g) => `<a href="#${g.file.replace(/\.md$/, '')}">${g.file.replace(/\.md$/, '')} <small>${g.items.length}</small></a>`)
  .join('');

const total = groups.reduce((n, g) => n + g.items.length, 0);

const html = `<!doctype html>
<html lang="fa" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Morvariz — Social content review (${total})</title>
<style>
  :root{--bg:#f4f7fb;--card:#fff;--ink:#0f1e2e;--muted:#5b6b7c;--line:#dce3ec;--accent:#1f6feb}
  *{box-sizing:border-box}
  body{margin:0;background:var(--bg);color:var(--ink);font-family:"Segoe UI",Tahoma,system-ui,sans-serif}
  header.top{padding:36px clamp(16px,4vw,56px) 6px}
  h1{margin:0 0 6px;font-size:clamp(1.3rem,3vw,2rem)}
  header.top p{margin:0;color:var(--muted)}
  nav{display:flex;flex-wrap:wrap;gap:8px;padding:16px clamp(16px,4vw,56px)}
  nav a{background:#fff;border:1px solid var(--line);border-radius:999px;padding:6px 12px;text-decoration:none;color:var(--ink);font-size:.82rem}
  nav small{color:var(--muted)}
  h2{padding:26px clamp(16px,4vw,56px) 0;margin:0;font-size:1rem}
  h2 small{font-weight:400;color:var(--muted);font-size:.8rem}
  .grid{display:grid;gap:18px;padding:14px clamp(16px,4vw,56px) 24px;grid-template-columns:repeat(auto-fill,minmax(340px,1fr))}
  .entry{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:14px;display:flex;flex-direction:column;gap:8px;box-shadow:0 8px 24px -20px rgba(15,30,46,.5)}
  .entry header{display:flex;align-items:center;gap:8px}
  .entry .id{font:600 11px/1 ui-monospace,monospace;color:var(--muted)}
  .entry .pill{margin-inline-start:auto;font-size:.68rem;background:#eef4ff;color:#1f4fb8;border-radius:999px;padding:3px 8px;white-space:nowrap}
  .shot{display:block;border-radius:10px;overflow:hidden;border:1px solid var(--line);max-height:220px}
  .shot img{display:block;width:100%;height:auto;max-height:220px;object-fit:cover;object-position:top}
  .hook{font-weight:700;margin:0}
  .body{font-size:.84rem;line-height:1.75;color:#33475c;margin:0;white-space:normal}
  .slides{font:12px/1.7 ui-monospace,monospace;background:#f6f8fb;border-radius:10px;padding:10px;margin:0;white-space:pre-wrap;color:#33475c;direction:ltr;text-align:left}
  .entry footer{display:flex;flex-direction:column;gap:4px;border-top:1px solid var(--line);padding-top:8px;font-size:.75rem;color:var(--muted)}
  .entry footer span{color:#1f4fb8;font-weight:600}
  .entry footer code{font-size:.68rem;word-break:break-word}
  @media(max-width:600px){.grid{grid-template-columns:1fr}}
</style>
</head>
<body>
<header class="top">
  <h1>Morvariz — Social content review</h1>
  <p>${total} pieces · ${groups.length} files · four languages · LinkedIn + Instagram</p>
</header>
<nav>${nav}</nav>
${sections}
</body>
</html>`;

function escapeHtml(s) {
  return String(s ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

await writeFile(path.join(DIR, 'preview.html'), html, 'utf8');
console.log(`Preview: ${path.join(DIR, 'preview.html')} (${total} entries, ${groups.length} files)`);
