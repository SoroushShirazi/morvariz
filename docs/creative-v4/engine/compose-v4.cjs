/*
 * MORVARIZ / اتاق پرونده — 8 ten-slide editorial Instagram carousels (1080x1350 JPEG).
 *
 * Theme: a forensic dossier on a dark midnight desk. Every episode is a synthetic
 * demo case with 10 exhibits: cover, cold open, two evidence sheets, failure map,
 * cost poster, rule card, Morvariz record, bench card, closing.
 *
 * Run: node Morvariz-Content-Studio/00-Brand-System/templates/compose-case-room.cjs [--only=cr-001]
 */
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { chromium } = require(path.resolve(__dirname, '../../../frontend/node_modules/playwright'));
let episodes = require(path.resolve(__dirname, '../../../Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs'));
// runtime identity scrub for slide-visible strings (source data untouched)
function scrubStringV4(s) {
  return String(s)
    .replace(/des Case Room/gi, 'der Morvariz-Reihe')
    .replace(/dem Case Room/gi, 'der Morvariz-Reihe')
    .replace(/Case Room/gi, 'Morvariz')
    .replace(/CASE ROOM/g, 'Morvariz')
    .replace(/CaseRoom/g, '')
    .replace(/اتاق پرونده\s*•\s*/g, '')
    .replace(/اتاق پرونده/g, '')
    .replace(/•\s*پروندهٔ [۰-۹\d]+/g, '')
    .replace(/پروندهٔ [۰-۹\d]+(?=\s*$)/g, '')
    .replace(/•\s*[۰-۹0-9]{2,3}(?=\s*•|\s*$)/g, '')
    .replace(/^\s*•\s*/g, '')
    .replace(/\s*•\s*$/g, '')
    .replace(/  +/g, ' ')
    .trim()
    .replace(/^[•·.\s]+$/, '');
}
function scrubDeepV4(v) {
  if (typeof v === 'string') return scrubStringV4(v);
  if (Array.isArray(v)) return v.map(scrubDeepV4);
  if (v && typeof v === 'object') return Object.fromEntries(Object.entries(v).map(([k, x]) => [k, scrubDeepV4(x)]));
  return v;
}
episodes = scrubDeepV4(episodes);
// Accuracy replacements (docs/creative-v4/05-accuracy-v4.md) — slide-visible strings only.
function walkStrings(o, fn) {
  if (typeof o === 'string') return fn(o);
  if (Array.isArray(o)) return o.map((x) => walkStrings(x, fn));
  if (o && typeof o === 'object') return Object.fromEntries(Object.entries(o).map(([k, x]) => [k, walkStrings(x, fn)]));
  return o;
}
function epReplace(slug, pairs) {
  const i = episodes.findIndex((e) => e.slug === slug);
  if (i < 0) return;
  let ep = episodes[i];
  for (const [oldS, newS] of pairs) ep = walkStrings(ep, (s) => s.split(oldS).join(newS));
  episodes[i] = ep;
}
epReplace('cr-001-version', [
  ['نسخهٔ قبلی پاک نمی‌شود؛ کنارش می‌ماند تا قابل برگشت باشد.', 'نسخهٔ قبلی پاک نمی‌شود؛ کنارش می‌ماند تا سابقه و دلیل تغییر معلوم باشد.'],
]);
epReplace('cr-002-impression', [
  ['وضعیت کار تا رسیدن پاسخ «در انتظار» بماند، نه «در جریان».', 'تا رسیدن پاسخ، کار با سؤال باز روی پرونده بماند و در جریان نشان داده نشود؛ در صف تولید یعنی متوقف (Blocked)، نه در حال انجام.'],
  ['«در انتظار پاسخ» یک حالت واقعی است، نه تأخیر پنهان.', '«سؤال باز» یعنی کار عمداً متوقف است، نه اینکه جایی گم شده باشد.'],
]);
epReplace('cr-005-release', [
  ['نام تصمیم‌گیرنده مشخص است', 'نام تصمیم‌گیرندهٔ مجاز و تاریخ انقضا مشخص است'],
  ['یک مورد تولید', 'یک مورد بازِ بازبینی'],
]);
epReplace('cr-006-delivery', [
  ['روش ارسال و کد رهگیری روی همان پرونده ثبت شود.', 'روش ارسال ثبت شود؛ کد رهگیری، اگر هست، به‌صورت دستی همان‌جا بماند.'],
  ['کد رهگیری به همان محموله وصل است', 'روش ارسال ثبت است و کد رهگیری دستی، اگر پیک است، روی محموله هست'],
  ['روش ارسال و کد رهگیری ثبت شد', 'تحویل به حامل ثبت شد؛ روش ارسال و کد رهگیری دستی نشست'],
]);
epReplace('cr-009-equipment', [
  ['از صف تولید و کارت دستگاه معلوم شد کدام کارها منتظر این دستگاه‌اند', 'از صف تولید و کارت دستگاه معلوم شد کدام کارها روی محدودهٔ کاری این دستگاه برنامه‌ریزی شده‌اند'],
]);
epReplace('cr-014-status', [
  ['مرحله به «در تولید» تغییر کرد', 'مرحلهٔ کار در تسک تولید به «در حال انجام» رفت'],
  ['برآورد تحویل روی پرونده ثبت شد (داخلی)', 'برآورد تحویل از برنامهٔ منتشرشده روی پرونده خوانده شد'],
]);
epReplace('cr-015-shift', [
  ['کار دوم به «منتظر تأیید» رفت', 'کار دوم با برچسب منتظر تأیید در صف ماند'],
]);
epReplace('cr-016-signature', [
  ['به همان نسخهٔ فعال وصل', 'به همان نسخهٔ فایل وصل'],
  ['نسخهٔ ۲ ثبت شد', 'نسخهٔ ۲ فایل طراحی ثبت شد'],
  ['نسخهٔ ۲ را تأیید کرد', 'نسخهٔ ۲ فایل طراحی را تأیید کرد'],
]);
epReplace('cr-017-files', [
  ['پیوست نسخهٔ فعال', 'پیوست همان پرونده؛ فایل طراحی با نسخهٔ مشخص'],
  ['هر فایل به نسخهٔ مشخصی از پرونده وصل شود.', 'فایل طراحی به نسخهٔ مشخص خودش وصل شود؛ پیوست‌ها به خود پرونده وصل‌اند.'],
]);
{
  const e006 = episodes.find((e) => e.slug === 'cr-006-delivery');
  if (e006) {
    e006.root.nodes[1].label = 'تحویل به حامل (پیک)';
    e006.root.nodes[2].label = 'رسید';
    e006.root.nodes[2].sub = 'نام گیرنده ثبت نشد';
    e006.morvariz.rows[2].who = 'ارسال';
  }
  const e008 = episodes.find((e) => e.slug === 'cr-008-stock');
  if (e008 && !String(e008.root.verdict || '').trim()) e008.root.verdict = 'رزرو را روی پرونده ثبت کن، نه در ذهن انباردار.';
  const e009 = episodes.find((e) => e.slug === 'cr-009-equipment');
  if (e009) e009.evidence.steps = ['فعال', 'خارج از سرویس', 'بازگشت به خط'];
}
const { buildZineCss } = require('./zine-v4.cjs');

const ROOT = path.resolve(__dirname, '../../..');
const OUT = path.resolve(__dirname, '../../../deliverables/MORVARIZ-CREATIVE-V4');
const ESTEDAD = path.resolve(ROOT, 'Morvariz-Content-Studio/00-Brand-System/fonts/estedad');
const FRONT_FONTS = path.resolve(ROOT, 'frontend/public/fonts');
const ICON = pathToFileURL(path.resolve(ROOT, 'frontend/public/icons/icon-192.png')).href;

const fileUrl = (p) => pathToFileURL(p).href;
const fa = (value) => String(value).replace(/\d/g, (d) => '۰۱۲۳۴۵۶۷۸۹'[d]);

const fontFace = (family, weight, file) =>
  `@font-face{font-family:'${family}';font-weight:${weight};font-style:normal;src:url('${fileUrl(file)}') format('woff2');}`;
const ff = fontFace;

const zineCss = buildZineCss({
  fileUrl,
  lalezar: path.join(ROOT, 'Morvariz-Content-Studio/00-Brand-System/fonts/lalezar/Lalezar-Regular.ttf'),
  shabnam: {
    regular: path.join(ROOT, 'Morvariz-Content-Studio/00-Brand-System/fonts/shabnam/Shabnam.woff2'),
    medium: path.join(ROOT, 'Morvariz-Content-Studio/00-Brand-System/fonts/shabnam/Shabnam-Medium.woff2'),
    bold: path.join(ROOT, 'Morvariz-Content-Studio/00-Brand-System/fonts/shabnam/Shabnam-Bold.woff2'),
  },
});
const NOISE =
  "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='220' height='220'%3E%3Cfilter id='n'%3E%3CfeTurbulence type='fractalNoise' baseFrequency='.9' numOctaves='2' stitchTiles='stitch'/%3E%3C/filter%3E%3Crect width='100%25' height='100%25' filter='url(%23n)' opacity='.52'/%3E%3C/svg%3E";

const css = `
${ff('Estedad', 400, path.join(ESTEDAD, 'Estedad-Regular.woff2'))}
${ff('Estedad', 500, path.join(ESTEDAD, 'Estedad-Medium.woff2'))}
${ff('Estedad', 700, path.join(ESTEDAD, 'Estedad-Bold.woff2'))}
${ff('Estedad', 800, path.join(ESTEDAD, 'Estedad-ExtraBold.woff2'))}
${ff('Estedad', 900, path.join(ESTEDAD, 'Estedad-Black.woff2'))}
${ff('Vazirmatn', 400, path.join(FRONT_FONTS, 'Vazirmatn-arabic-400.woff2'))}
${ff('Vazirmatn', 500, path.join(FRONT_FONTS, 'Vazirmatn-arabic-500.woff2'))}
${ff('Vazirmatn', 700, path.join(FRONT_FONTS, 'Vazirmatn-arabic-700.woff2'))}
${ff('Manrope', 600, path.join(FRONT_FONTS, 'Manrope-latin-600.woff2'))}
${ff('Manrope', 700, path.join(FRONT_FONTS, 'Manrope-latin-700.woff2'))}
${ff('Manrope', 800, path.join(FRONT_FONTS, 'Manrope-latin-800.woff2'))}
@font-face{font-family:'SpaceGrotesk';src:url('${fileUrl(path.resolve(ROOT, 'docs/morvariz-creative-v3/fonts-src/SpaceGrotesk-Variable.ttf'))}') format('truetype');font-weight:300 700;font-style:normal;}
*{box-sizing:border-box;margin:0;padding:0}
html,body{width:1080px;height:1350px;background:#07121E;color:#EFE5D4;font-family:'Vazirmatn','Estedad',sans-serif;direction:rtl;-webkit-font-smoothing:antialiased}
.slide{position:relative;width:1080px;height:1350px;padding:42px 56px 30px;display:flex;flex-direction:column;overflow:hidden;background:var(--bg);color:var(--fg)}
.dark{--bg:#07121E;--fg:#EFE5D4;--muted:#92A8B8;--rule:rgba(239,229,212,.2);--paper:#EFE5D4;--paper-fg:#10151A;--paper-muted:#5D665F;--panel:#0A2131;--shadow:rgba(0,0,0,.45);--ghost:rgba(127,224,212,.12)}
.teal{--bg:#0B3C42;--fg:#EFE7D8;--muted:#B4D3D1;--rule:rgba(239,231,216,.22);--paper:#EFE5D4;--paper-fg:#10151A;--paper-muted:#58625D;--panel:#082F34;--shadow:rgba(0,0,0,.38);--ghost:rgba(242,179,92,.14)}
.desk{--bg:#081826;--fg:#EFE5D4;--muted:#93A9B8;--rule:rgba(239,229,212,.2);--paper:#F2E9D9;--paper-fg:#10151A;--paper-muted:#5E665F;--panel:#0B2233;--shadow:rgba(0,0,0,.48);--ghost:rgba(127,224,212,.11)}
.ink{--bg:#0F0E0D;--fg:#EFE5D4;--muted:#B4A997;--rule:rgba(239,229,212,.2);--paper:#EFE5D4;--paper-fg:#10151A;--paper-muted:#5F5A50;--panel:#181614;--shadow:rgba(0,0,0,.5);--ghost:rgba(255,91,46,.16)}
.bone{--bg:#EFE5D4;--fg:#10151A;--muted:#5F675F;--rule:rgba(16,21,26,.22);--paper:#FAF3E7;--paper-fg:#10151A;--paper-muted:#5F675F;--panel:#E4D9C6;--shadow:rgba(16,21,26,.16);--ghost:rgba(16,21,26,.07)}
.grid:before{content:'';position:absolute;inset:0;background-image:linear-gradient(var(--rule) 1px,transparent 1px),linear-gradient(90deg,var(--rule) 1px,transparent 1px);background-size:54px 54px;opacity:.28;pointer-events:none}
.slide:after{content:'';position:absolute;inset:0;background-image:url("${NOISE}");background-size:220px 220px;opacity:.12;mix-blend-mode:overlay;pointer-events:none;z-index:20}
.rail-top,.rail-bottom{position:relative;z-index:10;display:flex;align-items:center;justify-content:space-between;gap:18px;font-family:'Vazirmatn',sans-serif}
.rail-top{height:40px}
.mast{display:flex;align-items:center;gap:10px;font-family:'Manrope',sans-serif;font-weight:800;font-size:19px;letter-spacing:.12em;color:var(--fg)}
.mast img{width:28px;height:28px;border-radius:7px;display:block}
.mast .sep{opacity:.4;letter-spacing:0}
.mast .fa{font-family:'Estedad',sans-serif;letter-spacing:0;font-weight:700;font-size:21px}
.case-tag{font-family:'Estedad',sans-serif;font-size:22px;font-weight:700;color:var(--muted);letter-spacing:0}
.case-tag b{color:var(--acc);font-weight:900;margin:0 4px}
.content{position:relative;z-index:5;flex:1;min-height:0;padding:30px 0 20px}
.rail-bottom{border-top:2px solid var(--rule);padding-top:11px;font-family:'Manrope','Vazirmatn',sans-serif;font-size:16px;letter-spacing:.06em;color:var(--muted)}
.rail-bottom .pg{font-family:'Estedad',sans-serif;font-size:20px;font-weight:700;letter-spacing:.02em;color:var(--fg)}
.rail-bottom .mid{letter-spacing:0;font-family:'Vazirmatn',sans-serif}
.rail-bottom .end{opacity:.8}
.kicker{display:flex;align-items:center;gap:12px;font-family:'Estedad',sans-serif;font-size:24px;font-weight:700;color:var(--acc);margin-bottom:18px}
.kicker:before{content:'';width:40px;height:5px;background:currentColor;display:block;flex:none}
.mono{font-family:'Manrope',sans-serif;direction:ltr;unicode-bidi:isolate;font-weight:700}
.display{font-family:'Estedad',sans-serif;font-weight:900;letter-spacing:0}
.stamp{display:inline-block;border:3px solid var(--acc);outline:2px solid var(--acc);outline-offset:4px;color:var(--acc);padding:9px 18px 7px;font-family:'Estedad',sans-serif;font-size:23px;font-weight:800;transform:rotate(-3deg);line-height:1.2}
.sheet{position:relative;background:var(--paper);color:var(--paper-fg);box-shadow:14px 16px 0 var(--shadow);border:2px solid rgba(16,21,26,.9)}
.tape{position:absolute;width:118px;height:32px;background:#D9C79E;opacity:.92;border-left:2px dashed rgba(16,21,26,.18);border-right:2px dashed rgba(16,21,26,.18);z-index:4}
.pill{display:inline-flex;align-items:center;padding:4px 13px 3px;border:2px solid var(--rule);font-family:'Estedad',sans-serif;font-size:20px;font-weight:700;line-height:1.4}
.pill.acc{border-color:var(--acc);color:var(--acc)}

/* ---------- 01 cover ---------- */
.cover{position:relative;flex:1;min-height:0;display:flex;flex-direction:column}
.cover .eyebrow{font-family:'Estedad',sans-serif;font-size:28px;font-weight:700;color:var(--acc);display:flex;align-items:center;gap:14px;margin-bottom:24px}
.cover .eyebrow i{width:52px;height:5px;background:currentColor;display:block}
.cover-title{font-family:'Estedad',sans-serif;font-weight:900;font-size:112px;line-height:1.08;max-width:940px;letter-spacing:0}
.cover-hook{font-size:36px;line-height:1.7;color:var(--muted);max-width:850px;margin-top:22px;font-weight:400}
.cover-bottom{margin-top:auto;display:flex;align-items:flex-end;justify-content:space-between;gap:34px;padding-top:16px}
.cover-art{position:relative;width:438px;height:438px;flex:none;background:rgba(127,224,212,.035);border:2px solid var(--rule);padding:14px}
.cover-art:before,.cover-art:after{content:'';position:absolute;width:30px;height:30px;border:3px solid var(--acc);z-index:2}
.cover-art:before{right:-2px;top:-2px;border-left:0;border-bottom:0}
.cover-art:after{left:-2px;bottom:-2px;border-right:0;border-top:0}
.cover-art .art-index{position:absolute;right:14px;top:12px;font-family:'Manrope',sans-serif;font-size:15px;font-weight:700;letter-spacing:.12em;color:var(--muted);z-index:3}
.cover-art svg{width:100%;height:100%;display:block;position:relative;z-index:2}
.cover-art .art-cap{position:absolute;left:14px;bottom:10px;font-size:17px;color:var(--muted);z-index:3}
.cover-facts{flex:1;position:relative;padding-bottom:8px}
.fact-sheet{position:relative;background:var(--paper);color:var(--paper-fg);padding:26px 28px 22px;transform:rotate(-1.4deg);box-shadow:12px 14px 0 var(--shadow);border:2px solid #10151a}
.fact-sheet .fhead{display:flex;justify-content:space-between;align-items:center;border-bottom:2px solid rgba(16,21,26,.25);padding-bottom:12px;margin-bottom:12px;font-family:'Estedad',sans-serif;font-weight:800;font-size:26px}
.fact-sheet .row{display:flex;justify-content:space-between;gap:14px;padding:10px 0;border-bottom:1px dashed rgba(16,21,26,.25);font-size:23px;line-height:1.5}
.fact-sheet .row:last-of-type{border-bottom:0}
.fact-sheet .row span{color:var(--paper-muted)}
.fact-sheet .row b{font-family:'Estedad',sans-serif;font-weight:700}
.cover-stamp{position:absolute;left:18px;bottom:-26px;z-index:4;background:var(--bg);padding:0 6px}
.cover-ghost{position:absolute;left:-36px;bottom:56px;font-family:'Estedad',sans-serif;font-weight:900;font-size:420px;line-height:.8;color:transparent;-webkit-text-stroke:2px var(--ghost);pointer-events:none;z-index:0;letter-spacing:0}
.cover .content-z{position:relative;z-index:2}

/* ---------- 02 scene ---------- */
.scene{height:100%;display:flex;flex-direction:column}
.scene-top{display:flex;justify-content:space-between;align-items:flex-end;gap:24px}
.scene-time{font-family:'Estedad',sans-serif;font-weight:900;font-size:168px;line-height:.95;color:var(--fg);letter-spacing:0;direction:rtl}
.scene-place{font-family:'Estedad',sans-serif;font-weight:700;font-size:30px;color:var(--acc);margin-top:10px}
.scene-clock{width:210px;height:210px;border:3px solid var(--rule);border-radius:50%;position:relative;flex:none;margin-bottom:14px}
.scene-clock i{position:absolute;left:50%;top:50%;width:3px;height:76px;background:var(--acc);transform-origin:bottom center;transform:translate(-50%,-100%) rotate(118deg)}
.scene-clock i+i{height:56px;background:var(--fg);transform:translate(-50%,-100%) rotate(205deg);width:4px}
.scene-clock b{position:absolute;left:50%;top:50%;width:14px;height:14px;background:var(--acc);border-radius:50%;transform:translate(-50%,-50%)}
.scene-lead{font-size:39px;line-height:1.78;margin-top:26px;max-width:930px;color:var(--fg)}
.scene-lines{margin-top:auto;display:flex;flex-direction:column;gap:14px;padding-top:20px}
.qstrip{display:flex;align-items:baseline;gap:20px;background:var(--panel);border-right:6px solid var(--acc);padding:18px 24px 16px;font-size:32px;line-height:1.55}
.qstrip:nth-child(2){margin-right:44px;border-right-color:var(--fg)}
.qstrip:nth-child(3){margin-right:88px;border-right-color:var(--muted)}
.qstrip .who{font-family:'Estedad',sans-serif;font-weight:800;font-size:24px;color:var(--acc);flex:none;min-width:82px}
.qstrip:nth-child(2) .who{color:var(--fg)}
.qstrip:nth-child(3) .who{color:var(--muted)}

/* ---------- 03 evidence ---------- */
.ev{position:relative;height:100%;display:flex;flex-direction:column}
.ev-head{display:flex;justify-content:space-between;align-items:flex-start;height:66px}
.ev-wrap{position:relative;flex:1;display:flex;align-items:center;justify-content:center}
.ev-sheet{width:872px;padding:30px 36px 26px;transform:rotate(-1.1deg);z-index:2}
.ev-sheet .shead{display:flex;justify-content:space-between;align-items:flex-start;gap:20px;border-bottom:3px solid #10151a;padding-bottom:16px}
.ev-sheet .etitle{font-family:'Estedad',sans-serif;font-weight:900;font-size:46px;line-height:1.25;color:#10151a}
.ev-sheet .esub{font-size:22px;color:var(--paper-muted);margin-top:6px}
.ev-sheet .code{font-family:'Manrope',sans-serif;font-weight:800;font-size:22px;direction:ltr;color:#10151a;border:2px solid #10151a;padding:5px 10px;white-space:nowrap}
.ev-visual{margin-top:18px}
.ev-rows{margin-top:16px;border-top:2px solid rgba(16,21,26,.22)}
.ev-rows .r{display:flex;gap:18px;align-items:baseline;padding:9px 0;border-bottom:1px solid rgba(16,21,26,.16);font-size:25px;line-height:1.45}
.ev-rows .r:last-child{border-bottom:0}
.ev-rows .r b{font-family:'Estedad',sans-serif;font-weight:800;color:#10151a;flex:none;min-width:186px}
.ev-rows .r span{color:#2C3338}
.ev-note{position:absolute;z-index:3;background:#10151a;color:#EFE5D4;border:2px solid var(--acc);padding:13px 18px 11px;font-family:'Estedad',sans-serif;font-weight:700;font-size:23px;line-height:1.45;max-width:252px;box-shadow:8px 9px 0 var(--shadow)}
.ev-note:before{content:'';position:absolute;top:-3px;right:26px;width:36px;height:8px;background:var(--acc)}
.ev-note.n1{right:-22px;top:96px;transform:rotate(2.4deg)}
.ev-note.n2{left:-22px;bottom:44px;transform:rotate(-2.2deg)}
.chatline{display:flex;gap:14px;align-items:flex-start;margin-bottom:8px}
.chatline .t{font-family:'Manrope',sans-serif;font-weight:700;font-size:19px;color:var(--paper-muted);direction:ltr;flex:none;width:64px;padding-top:6px}
.chatline .b{background:#E2D7C4;border:1.5px solid rgba(16,21,26,.35);padding:9px 16px 8px;font-size:24px;line-height:1.5;color:#10151a}
.chatline.hot .b{background:#F6D9CE;border-color:var(--acc)}
.mini-scan{display:flex;align-items:center;gap:22px;background:#E7DDCB;border:2px solid rgba(16,21,26,.25);padding:10px 18px}
.mini-scan svg{width:230px;height:120px;flex:none}
.mini-scan .lab{font-family:'Estedad',sans-serif;font-weight:700;font-size:22px;color:#10151a;line-height:1.5}
.mini-shades{display:flex;gap:10px;align-items:stretch;background:#E7DDCB;border:2px solid rgba(16,21,26,.25);padding:12px 16px}
.shade-tab{flex:1;border:2px solid rgba(16,21,26,.35);background:#F7F0E4;padding:8px 8px 6px;text-align:center;font-family:'Manrope',sans-serif;font-weight:800;font-size:20px;color:#10151a}
.shade-tab i{display:block;height:38px;margin-bottom:6px}
.shade-tab.hot{border-color:var(--acc);border-width:3px;box-shadow:0 0 0 2px var(--acc) inset;transform:translateY(-4px)}
.mini-gauge{display:flex;align-items:center;gap:24px;background:#E7DDCB;border:2px solid rgba(16,21,26,.25);padding:8px 20px}
.mini-gauge svg{width:160px;height:110px;flex:none}
.mini-gauge .gtext{font-family:'Estedad',sans-serif;font-weight:800;font-size:26px;color:#10151a;line-height:1.55}
.mini-order{display:grid;grid-template-columns:repeat(2,1fr);gap:10px 16px;background:#E7DDCB;border:2px solid rgba(16,21,26,.25);padding:14px 16px}
.order-cell{border-bottom:2px dashed rgba(16,21,26,.32);padding:4px 0 7px;display:flex;justify-content:space-between;gap:12px;font-size:22px;color:#10151a}
.order-cell b{font-family:'Estedad',sans-serif;font-weight:700}
.order-cell.empty b{color:#B43A1A}
.mini-ship{display:flex;align-items:center;gap:8px;background:#E7DDCB;border:2px solid rgba(16,21,26,.25);padding:14px 16px}
.ship-step{flex:1;text-align:center;font-family:'Estedad',sans-serif;font-weight:700;font-size:20px;color:#10151a;position:relative;padding-top:30px}
.ship-step:before{content:'';position:absolute;top:4px;left:50%;transform:translateX(-50%);width:18px;height:18px;border:3px solid #10151a;border-radius:50%;background:#F7F0E4}
.ship-step.done:before{background:#10151a}
.ship-step.missing:before{border-color:#B43A1A;background:#F7D8CD}
.ship-step.missing{color:#B43A1A}
.ship-step:after{content:'';position:absolute;top:12px;right:-50%;width:100%;height:2px;background:rgba(16,21,26,.35);z-index:-1}
.ship-step:first-child:after{display:none}
.mini-invoice{display:flex;gap:10px;align-items:stretch;background:#E7DDCB;border:2px solid rgba(16,21,26,.25);padding:12px 16px}
.mini-invoice .inv{flex:1;border:1.5px solid rgba(16,21,26,.35);background:#F7F0E4;padding:9px 10px}
.mini-invoice .inv b{display:block;font-family:'Estedad',sans-serif;font-size:20px;margin-bottom:6px;color:#10151a}
.mini-invoice .inv i{display:block;height:7px;background:rgba(16,21,26,.22);margin-bottom:6px}
.mini-invoice .inv i:last-child{width:58%;margin-bottom:0}
.mini-invoice .inv.hot{border-color:#B43A1A;background:#F7D8CD}
.mini-invoice .inv.hot b{color:#B43A1A}
.mini-stock{display:flex;align-items:center;gap:22px;background:#E7DDCB;border:2px solid rgba(16,21,26,.25);padding:12px 18px}
.barcode{height:64px;flex:1;background:repeating-linear-gradient(90deg,#10151a 0 3px,transparent 3px 7px,#10151a 7px 10px,transparent 10px 16px,#10151a 16px 18px,transparent 18px 24px)}
.mini-stock .tagbox{font-family:'Manrope',sans-serif;font-weight:800;font-size:20px;color:#10151a;border:2px solid #10151a;padding:7px 12px;direction:ltr;white-space:nowrap}

/* ---------- 04 compare ---------- */
.cmp{height:100%;display:flex;flex-direction:column;position:relative}
.cmp-grid{display:grid;grid-template-columns:1fr 72px 1fr;align-items:stretch;gap:0;margin-top:4px;flex:1;min-height:0}
.cmp-col{position:relative;overflow:hidden;background:var(--paper);color:var(--paper-fg);border:2px solid #10151a;box-shadow:12px 14px 0 var(--shadow);padding:24px 26px 22px;display:flex;flex-direction:column}
.cmp-ghost{position:absolute;left:14px;bottom:-36px;font-family:'Manrope',sans-serif;font-weight:800;font-size:170px;line-height:1;color:transparent;-webkit-text-stroke:2px rgba(16,21,26,.18);direction:ltr;pointer-events:none;z-index:0}
.cmp-col > *:not(.cmp-ghost){position:relative;z-index:1}
.cmp-col.right{transform:rotate(1deg)}
.cmp-col.left{transform:rotate(-1deg)}
.cmp-head{display:flex;align-items:center;gap:12px;border-bottom:3px solid #10151a;padding-bottom:12px;margin-bottom:12px}
.cmp-head .tag{font-family:'Manrope',sans-serif;font-weight:800;font-size:20px;background:#10151a;color:#EFE5D4;padding:4px 10px 3px;direction:ltr}
.cmp-head h3{font-family:'Estedad',sans-serif;font-weight:900;font-size:36px;line-height:1.25;color:#10151a}
.cmp-col.right .cmp-head .tag{background:#0B4A4E}
.cmp-row{display:flex;justify-content:space-between;gap:14px;padding:13px 0;border-bottom:1px solid rgba(16,21,26,.18);font-size:24px;line-height:1.5;align-items:baseline}
.cmp-row:last-child{border-bottom:0}
.cmp-row .k{color:var(--paper-muted);font-size:21px}
.cmp-row .v{font-family:'Estedad',sans-serif;font-weight:700;color:#10151a;text-align:left}
.cmp-col.right .cmp-row.bad{background:#F7D8CD;margin:0 -10px;padding:13px 10px;border-bottom-color:transparent}
.cmp-col.right .cmp-row.bad .v{color:#A33112}
.cmp-mid{position:relative;display:flex;align-items:center;justify-content:center}
.cmp-mid .neq{width:62px;height:62px;border-radius:50%;background:var(--bg);border:3px solid var(--acc);color:var(--acc);font-family:'Estedad',sans-serif;font-weight:900;font-size:40px;display:flex;align-items:center;justify-content:center;z-index:3;line-height:1}
.cmp-mid .thread{position:absolute;top:0;bottom:0;left:50%;width:2px;background:repeating-linear-gradient(var(--acc) 0 7px,transparent 7px 14px);transform:translateX(-50%);z-index:1}
.cmp-bot{margin-top:20px}
.cmp-verdict{background:var(--acc);color:var(--bg);font-family:'Estedad',sans-serif;font-weight:900;font-size:37px;line-height:1.35;padding:14px 22px 12px;display:flex;align-items:center;gap:14px}
.cmp-verdict:before{content:'✕';font-family:'Manrope',sans-serif;font-weight:800;font-size:28px;flex:none}
.cmp-note{font-size:27px;line-height:1.65;color:var(--muted);margin-top:12px}

/* ---------- 05 root cause ---------- */
.root{height:100%;display:flex;flex-direction:column}
.root-statement{font-family:'Estedad',sans-serif;font-weight:800;font-size:56px;line-height:1.38;color:var(--fg);max-width:940px}
.root-map{margin-top:auto;position:relative}
.root-nodes{display:flex;align-items:stretch;gap:0}
.rnode{flex:1;background:var(--panel);border:2px solid var(--rule);padding:18px 16px 16px;position:relative;min-height:210px;display:flex;flex-direction:column}
.rnode .n{font-family:'Manrope',sans-serif;font-weight:800;font-size:18px;color:var(--acc);letter-spacing:.1em;margin-bottom:10px}
.rnode .l{font-family:'Estedad',sans-serif;font-weight:900;font-size:35px;line-height:1.25;color:var(--fg)}
.rnode .s{font-size:22px;line-height:1.5;color:var(--muted);margin-top:8px}
.rnode.broken{border-color:var(--acc);background:rgba(255,91,46,.08);box-shadow:0 0 0 3px var(--acc) inset}
.rnode.broken .n{color:var(--acc)}
.rconn{width:34px;flex:none;display:flex;align-items:center;justify-content:center;color:var(--muted);font-family:'Manrope',sans-serif;font-size:26px;font-weight:800}
.rconn.broken{color:var(--acc)}
.break-band{display:flex;align-items:flex-start;gap:14px;border-right:6px solid var(--acc);padding:14px 20px 12px 0;margin-top:20px;background:rgba(0,0,0,.14)}
.break-band .bl{font-family:'Estedad',sans-serif;font-weight:800;font-size:22px;color:var(--acc);flex:none;padding-top:4px}
.break-band .bt{font-size:27px;line-height:1.6;color:var(--fg)}
.root-verdict{margin-top:22px;font-family:'Estedad',sans-serif;font-weight:900;font-size:46px;line-height:1.35;color:var(--acc)}

/* ---------- 06 cost ---------- */
.cost{height:100%;display:flex;flex-direction:column;position:relative}
.cost-word{font-family:'Estedad',sans-serif;font-weight:900;font-size:198px;line-height:1;color:var(--acc);margin-top:12px;white-space:nowrap;letter-spacing:0}
.cost-ghost{position:absolute;left:-8px;top:70px;font-family:'Estedad',sans-serif;font-weight:900;font-size:198px;line-height:1;color:transparent;-webkit-text-stroke:2px var(--muted);opacity:.25;white-space:nowrap;pointer-events:none;letter-spacing:0}
.cost-rule{height:4px;background:var(--acc);width:170px;margin:18px 0 26px}
.cost-grid{display:grid;grid-template-columns:1.05fr .95fr;gap:36px;align-items:start}
.cost-lead{font-size:36px;line-height:1.75;color:var(--fg)}
.cost-impacts{display:flex;flex-direction:column;gap:0}
.imp{display:flex;gap:14px;align-items:flex-start;padding:12px 0;border-bottom:2px solid var(--rule);font-size:28px;line-height:1.55}
.imp:last-child{border-bottom:0}
.imp .dot{width:12px;height:12px;background:var(--acc);border-radius:50%;flex:none;margin-top:10px}
.cost-note{margin-top:auto;font-family:'Estedad',sans-serif;font-weight:800;font-size:30px;color:var(--muted);letter-spacing:.02em;border-top:2px solid var(--rule);padding-top:16px}
.halftone{position:absolute;left:-20px;bottom:70px;width:520px;height:220px;background-image:radial-gradient(var(--acc) 1.6px,transparent 1.8px);background-size:11px 11px;opacity:.22;pointer-events:none}

/* ---------- 07 rule ---------- */
.rule{height:100%;display:flex;flex-direction:column}
.rule-top{display:flex;justify-content:space-between;align-items:flex-start}
.rule .kicker{color:#B43A1A}
.stamp-ink{border:3px solid #B43A1A;outline:2px solid #B43A1A;outline-offset:4px;color:#B43A1A;padding:8px 16px 6px;font-family:'Estedad',sans-serif;font-weight:800;font-size:22px;transform:rotate(3deg)}
.rule-statement{font-family:'Estedad',sans-serif;font-weight:900;font-size:84px;line-height:1.24;color:#10151a;margin-top:20px;max-width:930px}
.rule-points{display:grid;grid-template-columns:repeat(2,1fr);gap:18px 26px;margin-top:auto}
.rule-point{border-top:4px solid #10151a;padding-top:12px}
.rule-point .num{font-family:'Manrope',sans-serif;font-weight:800;font-size:20px;color:#B43A1A;letter-spacing:.08em}
.rule-point .pt{font-family:'Estedad',sans-serif;font-weight:900;font-size:37px;line-height:1.3;color:#10151a;margin-top:2px}
.rule-point .pd{font-size:26px;line-height:1.6;color:#48504A;margin-top:5px}
.rule-foot{display:flex;justify-content:space-between;align-items:center;border-top:2px solid rgba(16,21,26,.25);margin-top:18px;padding-top:11px;font-size:20px;color:#5F675F}
.rule-foot b{font-family:'Manrope',sans-serif;letter-spacing:.08em;font-size:18px;color:#10151a}

/* ---------- 08 morvariz ---------- */
.mv{height:100%;display:flex;flex-direction:column;position:relative;overflow:hidden}
.mv-ghost{position:absolute;left:-16px;bottom:330px;font-family:'Manrope',sans-serif;font-weight:800;font-size:168px;letter-spacing:.02em;line-height:.8;color:transparent;-webkit-text-stroke:2px var(--ghost);direction:ltr;pointer-events:none;z-index:0;white-space:nowrap}
.mv-kicker,.mv-statement,.mv-ledger,.mv-footer{position:relative;z-index:1}
.mv-kicker{display:flex;align-items:center;gap:12px;margin-bottom:14px}
.mv-kicker .brandsm{width:30px;height:30px;border-radius:8px;display:block}
.mv-kicker span{font-family:'Manrope',sans-serif;font-weight:800;letter-spacing:.1em;font-size:19px;color:var(--acc)}
.mv-kicker b{font-family:'Estedad',sans-serif;font-weight:700;font-size:23px;color:var(--muted)}
.mv-statement{font-family:'Estedad',sans-serif;font-weight:800;font-size:48px;line-height:1.42;color:var(--fg);max-width:930px}
.mv-ledger{margin-top:auto;border:2px solid var(--rule);background:var(--panel);position:relative}
.mv-ledger:before{content:'';position:absolute;top:18px;bottom:18px;right:129px;width:2px;background:var(--rule)}
.mv-row{display:grid;grid-template-columns:96px 26px 124px 1fr 92px;gap:0;align-items:center;padding:15px 20px;border-bottom:2px solid var(--rule);position:relative}
.mv-row:last-child{border-bottom:0}
.mv-row .t{font-family:'Manrope',sans-serif;font-weight:700;font-size:20px;color:var(--acc);direction:ltr;text-align:right}
.mv-row .dot{width:13px;height:13px;border-radius:50%;background:var(--acc);position:relative;z-index:2;justify-self:center}
.mv-row .who{font-family:'Estedad',sans-serif;font-weight:800;font-size:24px;color:var(--fg);padding-right:8px}
.mv-row .txt{font-size:24px;line-height:1.5;color:var(--fg)}
.mv-row .pill{justify-self:end;border-color:var(--acc);color:var(--acc);font-size:18px;padding:2px 10px 1px;white-space:nowrap}
.mv-footer{margin-top:18px;font-size:28px;line-height:1.6;color:var(--muted);border-right:5px solid var(--acc);padding-right:18px}

/* ---------- 09 bench card ---------- */
.bench-wrap{position:relative;height:100%;display:flex;align-items:center;justify-content:center}
.bench-side{position:absolute;right:-34px;top:50%;transform:translateY(-50%) rotate(-90deg);font-family:'Manrope',sans-serif;font-weight:800;font-size:18px;letter-spacing:.24em;color:var(--muted);white-space:nowrap}
.bench-card{position:relative;width:864px;background:var(--paper);color:var(--paper-fg);border:2px solid #10151a;box-shadow:18px 20px 0 var(--shadow);padding:36px 42px 28px;transform:rotate(-1.3deg)}
.bench-punch{position:absolute;top:16px;left:50%;transform:translateX(-50%);display:flex;gap:16px}
.bench-punch i{width:14px;height:14px;border-radius:50%;background:var(--bg);display:block;opacity:.8}
.bench-sheet .kicker,.bench-card .kicker{color:#B43A1A;margin-bottom:12px;font-size:22px}
.bench-title{font-family:'Estedad',sans-serif;font-weight:900;font-size:52px;line-height:1.3;color:#10151a;max-width:760px}
.bench-items{margin-top:22px;border-top:3px solid #10151a}
.bench-item{display:flex;gap:18px;align-items:flex-start;padding:16px 0;border-bottom:2px solid rgba(16,21,26,.2)}
.bench-item .box{width:36px;height:36px;border:3px solid #10151a;flex:none;position:relative;margin-top:4px}
.bench-item:first-child .box:after{content:'';position:absolute;left:7px;top:-4px;width:14px;height:24px;border-right:4px solid #B43A1A;border-bottom:4px solid #B43A1A;transform:rotate(38deg)}
.bench-item .bt{font-family:'Estedad',sans-serif;font-weight:700;font-size:31px;line-height:1.55;color:#10151a}
.bench-foot{display:flex;justify-content:space-between;align-items:center;gap:18px;margin-top:18px}
.bench-foot .bar{width:180px;height:34px;background:repeating-linear-gradient(90deg,#10151a 0 2px,transparent 2px 6px,#10151a 6px 9px,transparent 9px 14px)}
.bench-foot span{font-size:20px;color:#5F675F;font-family:'Estedad',sans-serif;font-weight:700}
.bench-tape{position:absolute;right:60px;top:-18px;width:130px;height:34px;background:#D9C79E;border-left:2px dashed rgba(16,21,26,.2);border-right:2px dashed rgba(16,21,26,.2);transform:rotate(2deg);z-index:4}

/* ---------- 10 closing ---------- */
.close{height:100%;display:flex;flex-direction:column;position:relative}
.close-quote{font-family:'Estedad',sans-serif;font-weight:900;font-size:82px;line-height:1.28;color:var(--fg);max-width:940px;margin-top:14px}
.close-rule{width:180px;height:5px;background:var(--acc);margin:34px 0 28px}
.close-cta{font-size:36px;line-height:1.7;color:var(--fg);border-right:6px solid var(--acc);padding-right:22px;max-width:850px}
.close-bottom{margin-top:auto;display:flex;justify-content:space-between;align-items:flex-end;gap:24px;border-top:2px solid var(--rule);padding-top:18px}
.close-next span{display:block;font-family:'Estedad',sans-serif;font-size:20px;color:var(--muted);margin-bottom:4px}
.close-next b{font-family:'Estedad',sans-serif;font-weight:800;font-size:30px;color:var(--acc)}
.close-brand{font-family:'Manrope',sans-serif;font-weight:800;font-size:20px;letter-spacing:.12em;color:var(--fg);text-align:left;line-height:1.7;direction:ltr}
.close-brand i{display:block;font-style:normal;font-family:'Estedad',sans-serif;letter-spacing:0;font-weight:700;color:var(--muted);font-size:21px}
.close-ghost{position:absolute;left:-34px;bottom:54px;font-family:'Manrope',sans-serif;font-weight:800;font-size:210px;letter-spacing:.02em;line-height:.8;color:transparent;-webkit-text-stroke:2px var(--ghost);pointer-events:none;white-space:nowrap;direction:ltr}
`;

/* ------------------------------ motifs ------------------------------ */

function parseSceneTime(ep) {
  const raw = String(ep?.scene?.time ?? '۰۹:۰۰').replace(/[۰-۹]/g, (d) => '۰۱۲۳۴۵۶۷۸۹'.indexOf(d));
  const [h = 0, m = 0] = raw.split(':').map((v) => Number(v) || 0);
  return { h, m, minuteRot: m * 6, hourRot: ((h % 12) * 30 + m * 0.5) % 360 };
}

const motif = {
  version: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <path d="M90 140 Q90 70 200 66 L390 58 Q440 58 438 110 L430 308 Q430 350 382 352 L152 360 Q100 360 100 310 Z" fill="none" stroke="currentColor" stroke-width="4" transform="rotate(8 270 210)"/>
      <path d="M140 190 Q140 130 232 126 L412 116 Q462 114 462 166 L456 362 Q456 402 410 404 L180 412 Q138 412 138 368 Z" fill="none" stroke="currentColor" stroke-width="4" opacity=".85" transform="rotate(1 300 270)"/>
      <g transform="rotate(-7 280 310)">
        <rect x="118" y="172" width="340" height="292" fill="var(--bg)" stroke="currentColor" stroke-width="5"/>
        <path d="M152 230 H406 M152 270 H386 M152 310 H352 M152 350 H372" stroke="currentColor" stroke-width="4" opacity=".55"/>
        <rect x="300" y="386" width="112" height="50" fill="var(--acc)"/>
        <text x="356" y="421" text-anchor="middle" font-family="Manrope" font-weight="800" font-size="25" fill="var(--bg)">V2</text>
      </g>
      <path d="M470 110 Q530 160 484 230 Q446 292 412 250" fill="none" stroke="var(--acc)" stroke-width="6" stroke-dasharray="2 14"/>
      <path d="M508 92 L458 122 L488 154 Z" fill="var(--acc)"/>
      <path d="M58 430 Q130 486 220 466" fill="none" stroke="var(--acc)" stroke-width="5"/>
      <path d="M202 450 L224 466 L198 480" fill="none" stroke="var(--acc)" stroke-width="5"/>
      <g opacity=".55" fill="currentColor"><circle cx="78" cy="96" r="3"/><circle cx="100" cy="96" r="3"/><circle cx="122" cy="96" r="3"/><circle cx="78" cy="118" r="3"/><circle cx="100" cy="118" r="3"/><circle cx="122" cy="118" r="3"/><circle cx="78" cy="140" r="3"/><circle cx="100" cy="140" r="3"/><circle cx="122" cy="140" r="3"/></g>
    </g>`,
  arch: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <path d="M78 430 C64 258 160 126 298 122 C436 118 540 250 520 430 C512 486 470 500 442 460 C398 394 372 350 298 350 C224 350 198 398 152 462 C122 502 86 486 78 430 Z" fill="none" stroke="currentColor" stroke-width="5"/>
      <path d="M118 424 C110 288 188 180 298 176 C410 172 492 286 482 424" fill="none" stroke="currentColor" stroke-width="3" stroke-dasharray="4 10" opacity=".65"/>
      ${[0, 1, 2, 3, 4, 5, 6, 7].map((i) => { const a = (205 + i * 18.5) * Math.PI / 180; const x = 298 + Math.cos(a) * 158; const y = 340 + Math.sin(a) * 168; return `<circle cx="${x.toFixed(0)}" cy="${y.toFixed(0)}" r="13" fill="none" stroke="currentColor" stroke-width="3.5" opacity=".9"/>`; }).join('')}
      <path d="M96 404 C74 430 80 488 132 498 C178 506 208 454 192 412" fill="none" stroke="var(--acc)" stroke-width="6" stroke-dasharray="9 10"/>
      <circle cx="132" cy="454" r="46" fill="none" stroke="var(--acc)" stroke-width="4"/>
      <path d="M164 486 L208 530" stroke="var(--acc)" stroke-width="7"/>
      <path d="M104 300 L102 360 M78 332 L132 330" stroke="currentColor" stroke-width="3" opacity=".5"/>
      <g opacity=".55" fill="currentColor"><circle cx="440" cy="112" r="3"/><circle cx="462" cy="112" r="3"/><circle cx="484" cy="112" r="3"/><circle cx="440" cy="134" r="3"/><circle cx="462" cy="134" r="3"/><circle cx="484" cy="134" r="3"/></g>
    </g>`,
  clock: (ep) => { const t = parseSceneTime(ep); return `
    <g stroke-linecap="round" stroke-linejoin="round">
      <circle cx="300" cy="300" r="196" fill="none" stroke="currentColor" stroke-width="5"/>
      <circle cx="300" cy="300" r="168" fill="none" stroke="currentColor" stroke-width="3" stroke-dasharray="2 15" opacity=".7"/>
      ${Array.from({ length: 12 }, (_, i) => { const a = i * 30 * Math.PI / 180; const x1 = 300 + Math.sin(a) * 180, y1 = 300 - Math.cos(a) * 180, x2 = 300 + Math.sin(a) * 194, y2 = 300 - Math.cos(a) * 194; return `<path d="M${x1.toFixed(0)} ${y1.toFixed(0)} L${x2.toFixed(0)} ${y2.toFixed(0)}" stroke="currentColor" stroke-width="${i % 3 === 0 ? 6 : 3}"/>`; }).join('')}
      <g transform="rotate(${t.hourRot} 300 300)"><path d="M300 300 L300 160" stroke="var(--acc)" stroke-width="9"/></g>
      <g transform="rotate(${t.minuteRot} 300 300)"><path d="M300 300 L300 150" stroke="currentColor" stroke-width="7"/></g>
      <circle cx="300" cy="300" r="15" fill="var(--acc)"/>
      <path d="M238 82 Q300 40 362 82" fill="none" stroke="currentColor" stroke-width="6"/>
      <rect x="406" y="80" width="116" height="44" fill="var(--acc)"/>
      <text x="464" y="110" text-anchor="middle" font-family="Estedad" font-weight="800" font-size="24" fill="var(--bg)">امروز</text>
      <g transform="translate(56 470)">
        ${[0, 1, 2, 3].map((i) => `<rect x="${i * 118}" y="0" width="34" height="34" fill="none" stroke="${i === 1 ? 'var(--acc)' : 'currentColor'}" stroke-width="4"/><path d="M${i * 118 + 44} 22 H${i * 118 + 104}" stroke="currentColor" stroke-width="4" opacity=".6"/>`).join('')}
      </g>
      <path d="M64 102 L152 156 M152 102 L64 156" stroke="var(--acc)" stroke-width="5" opacity=".75"/>
    </g>`; },
  shades: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      ${[{ x: 64, y: 336, r: -17, c: '#F3E6CF', l: 'A1' }, { x: 150, y: 268, r: -9, c: '#EFD8B2', l: 'A2' }, { x: 250, y: 234, r: 0, c: '#E7C796', l: 'A3' }, { x: 352, y: 246, r: 9, c: '#D9B27E', l: 'B1' }, { x: 438, y: 302, r: 16, c: '#C99B66', l: 'B2' }].map((t) => `
        <g transform="rotate(${t.r} ${t.x + 52} ${t.y + 120})">
          <rect x="${t.x}" y="${t.y}" width="104" height="186" rx="8" fill="${t.c}" stroke="${t.l === 'A2' ? 'var(--acc)' : 'currentColor'}" stroke-width="${t.l === 'A2' ? 7 : 4}"/>
          <rect x="${t.x + 14}" y="${t.y + 74}" width="76" height="72" fill="${t.c}" stroke="currentColor" stroke-width="2.5"/>
          <text x="${t.x + 52}" y="${t.y + 52}" text-anchor="middle" font-family="Manrope" font-weight="800" font-size="28" fill="#10151a">${t.l}</text>
        </g>`).join('')}
      <circle cx="420" cy="126" r="58" fill="none" stroke="currentColor" stroke-width="4"/>
      <path d="M420 96 L437 132 L476 138 L447 164 L455 202 L420 182 L385 202 L393 164 L364 138 L403 132 Z" fill="var(--acc)" opacity=".9"/>
      <path d="M86 178 L206 178 M86 206 L172 206" stroke="currentColor" stroke-width="4" opacity=".55"/>
      <path d="M62 496 Q140 540 232 522" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="2 12"/>
      <path d="M216 508 L236 522 L214 538" fill="none" stroke="var(--acc)" stroke-width="5"/>
      <g opacity=".5" fill="currentColor"><circle cx="490" cy="420" r="3"/><circle cx="512" cy="420" r="3"/><circle cx="534" cy="420" r="3"/><circle cx="490" cy="442" r="3"/><circle cx="512" cy="442" r="3"/><circle cx="534" cy="442" r="3"/><circle cx="490" cy="464" r="3"/><circle cx="512" cy="464" r="3"/><circle cx="534" cy="464" r="3"/></g>
    </g>`,
  release: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <circle cx="268" cy="270" r="146" fill="none" stroke="currentColor" stroke-width="24" opacity=".22"/>
      <circle cx="268" cy="270" r="146" fill="none" stroke="var(--acc)" stroke-width="24" stroke-dasharray="804 918" transform="rotate(-90 268 270)"/>
      <text x="268" y="248" text-anchor="middle" font-family="Estedad" font-weight="900" font-size="78" fill="currentColor">۷/۸</text>
      <text x="268" y="302" text-anchor="middle" font-family="Estedad" font-weight="700" font-size="25" fill="currentColor" opacity=".75">بررسی‌شده</text>
      <path d="M420 330 L536 520 H304 Z" fill="var(--bg)" stroke="var(--acc)" stroke-width="8"/>
      <path d="M420 388 V450" stroke="var(--acc)" stroke-width="10"/>
      <circle cx="420" cy="482" r="6" fill="var(--acc)"/>
      <path d="M88 112 H272 M88 142 H200" stroke="currentColor" stroke-width="4" opacity=".5"/>
      <rect x="354" y="92" width="150" height="46" fill="none" stroke="var(--acc)" stroke-width="4" transform="rotate(3 429 115)"/>
      <text x="429" y="124" text-anchor="middle" font-family="Estedad" font-weight="800" font-size="23" fill="var(--acc)" transform="rotate(3 429 115)">هشدار باز</text>
      <path d="M462 434 Q528 460 542 502" fill="none" stroke="var(--acc)" stroke-width="4" stroke-dasharray="3 11"/>
    </g>`,
  parcel: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <path d="M126 250 L298 174 L470 250 L298 330 Z" fill="none" stroke="currentColor" stroke-width="5"/>
      <path d="M126 250 L126 410 L298 486 L298 330 Z" fill="none" stroke="currentColor" stroke-width="5"/>
      <path d="M470 250 L470 410 L298 486 L298 330 Z" fill="none" stroke="currentColor" stroke-width="5"/>
      <path d="M212 212 L384 290" stroke="var(--acc)" stroke-width="14"/>
      <path d="M126 410 L298 486 L470 410" fill="none" stroke="currentColor" stroke-width="3" opacity=".5"/>
      <path d="M64 388 C54 256 148 116 286 100 C408 86 516 154 540 270" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="3 13"/>
      <path d="M520 252 L540 274 L552 246" fill="none" stroke="var(--acc)" stroke-width="5"/>
      <circle cx="520" cy="398" r="42" fill="var(--bg)" stroke="var(--acc)" stroke-width="5"/>
      <path d="M520 372 C494 372 478 394 482 418 C486 438 506 448 528 440 C548 432 558 406 548 382 L520 398 Z" fill="var(--acc)"/>
      <rect x="356" y="476" width="196" height="66" fill="var(--paper)" stroke="currentColor" stroke-width="4" transform="rotate(-3 454 509)"/>
      <g transform="rotate(-3 454 509)" stroke="#10151a"><path d="M374 496 V520 M382 494 V522 M390 494 V520 M400 496 V522 M408 494 V518 M418 494 V522 M426 496 V522 M436 492 V520 M446 494 V522 M456 494 V518 M466 496 V522 M476 494 V520 M486 496 V522 M498 494 V520 M512 494 V522" stroke-width="3"/></g>
      <path d="M48 174 H142" stroke="currentColor" stroke-width="4" opacity=".5"/>
      <path d="M48 202 H112" stroke="currentColor" stroke-width="4" opacity=".5"/>
    </g>`,
  ledger: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <g transform="rotate(-4 290 300)">
        <path d="M122 58 H460 V540 L438 522 L416 542 L394 522 L372 542 L350 522 L328 542 L306 522 L284 542 L262 522 L240 542 L218 522 L196 542 L174 522 L152 542 L122 522 Z" fill="var(--bg)" stroke="currentColor" stroke-width="5"/>
        <path d="M160 114 H420 M160 154 H378 M160 194 H420 M160 234 H332" stroke="currentColor" stroke-width="4" opacity=".65"/>
        <path d="M160 278 H420" stroke="currentColor" stroke-width="5"/>
        <path d="M160 318 H330 M160 358 H380 M160 398 H300" stroke="currentColor" stroke-width="4" opacity=".5"/>
        <rect x="330" y="430" width="104" height="46" fill="var(--acc)"/>
        <text x="382" y="462" text-anchor="middle" font-family="Estedad" font-weight="900" font-size="24" fill="var(--bg)">مانده؟</text>
      </g>
      <circle cx="466" cy="154" r="56" fill="none" stroke="var(--acc)" stroke-width="5" transform="rotate(10 466 154)"/>
      <path d="M438 154 L460 176 L496 132" fill="none" stroke="var(--acc)" stroke-width="6" transform="rotate(10 466 154)"/>
      <path d="M58 436 Q130 470 210 446" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="2 12"/>
      <g opacity=".5" fill="currentColor"><circle cx="76" cy="120" r="3"/><circle cx="98" cy="120" r="3"/><circle cx="120" cy="120" r="3"/><circle cx="76" cy="142" r="3"/><circle cx="98" cy="142" r="3"/><circle cx="120" cy="142" r="3"/><circle cx="76" cy="164" r="3"/><circle cx="98" cy="164" r="3"/><circle cx="120" cy="164" r="3"/></g>
    </g>`,
  shelf: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <rect x="94" y="66" width="412" height="454" fill="none" stroke="currentColor" stroke-width="5"/>
      <path d="M94 196 H506 M94 326 H506 M94 452 H506" stroke="currentColor" stroke-width="5"/>
      ${[{ x: 122, y: 114, w: 94, h: 64, label: 'LOT' }, { x: 238, y: 102, w: 112, h: 76, label: 'ZR' }, { x: 372, y: 120, w: 86, h: 58, label: 'LOT' }].map((b) => `<rect x="${b.x}" y="${b.y}" width="${b.w}" height="${b.h}" fill="none" stroke="currentColor" stroke-width="3.5"/><text x="${b.x + b.w / 2}" y="${b.y + b.h / 2 + 7}" text-anchor="middle" font-family="Manrope" font-weight="700" font-size="18" fill="currentColor" opacity=".75">${b.label}</text>`).join('')}
      <rect x="126" y="236" width="108" height="72" fill="none" stroke="currentColor" stroke-width="3.5"/>
      <rect x="256" y="226" width="112" height="82" fill="none" stroke="var(--acc)" stroke-width="6" stroke-dasharray="10 9"/>
      <text x="312" y="274" text-anchor="middle" font-family="Estedad" font-weight="800" font-size="24" fill="var(--acc)">رزرو؟</text>
      <rect x="390" y="244" width="82" height="64" fill="none" stroke="currentColor" stroke-width="3.5"/>
      <rect x="124" y="374" width="94" height="60" fill="none" stroke="currentColor" stroke-width="3.5"/>
      <rect x="252" y="362" width="120" height="72" fill="none" stroke="currentColor" stroke-width="3.5"/>
      <path d="M282 380 V416 M302 376 V420 M322 382 V414" stroke="currentColor" stroke-width="4" opacity=".65"/>
      <path d="M64 494 Q150 548 260 520" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="2 12"/>
      <path d="M244 508 L264 520 L242 536" fill="none" stroke="var(--acc)" stroke-width="5"/>
      <g transform="rotate(6 452 84)"><rect x="378" y="52" width="150" height="62" fill="var(--paper)" stroke="currentColor" stroke-width="4"/><g stroke="#10151a" stroke-width="3"><path d="M392 68 V98 M400 66 V100 M409 66 V98 M419 68 V100 M428 66 V100 M438 66 V98 M448 68 V100 M458 66 V100 M468 66 V98 M478 68 V100 M490 66 V100 M502 66 V98 M512 68 V100"/></g></g>
    </g>`,
  machine: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <path d="M112 460 H488 M132 460 V222 Q132 172 188 166 H414 Q468 170 468 222 V460" fill="none" stroke="currentColor" stroke-width="6"/>
      <rect x="170" y="212" width="202" height="138" fill="none" stroke="currentColor" stroke-width="5"/>
      <path d="M196 248 H346 M196 286 H312" stroke="currentColor" stroke-width="4" opacity=".55"/>
      <circle cx="412" cy="262" r="34" fill="none" stroke="var(--acc)" stroke-width="6"/>
      <path d="M412 240 V262 L428 276" stroke="var(--acc)" stroke-width="5"/>
      <path d="M170 390 H400" stroke="currentColor" stroke-width="4"/>
      <path d="M248 438 L300 412 L352 438 M262 438 V470 M338 438 V470" fill="none" stroke="currentColor" stroke-width="5"/>
      <path d="M394 404 L470 476" stroke="var(--acc)" stroke-width="11"/>
      <path d="M452 448 L488 462 L478 494 L442 480 Z" fill="none" stroke="var(--acc)" stroke-width="5"/>
      <path d="M86 470 Q150 536 240 508" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="2 12"/>
      <g opacity=".5" fill="currentColor"><circle cx="92" cy="92" r="4"/><circle cx="116" cy="92" r="4"/><circle cx="140" cy="92" r="4"/><circle cx="92" cy="116" r="4"/><circle cx="116" cy="116" r="4"/><circle cx="140" cy="116" r="4"/><circle cx="92" cy="140" r="4"/><circle cx="116" cy="140" r="4"/><circle cx="140" cy="140" r="4"/></g>
    </g>`,
  tag: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <g transform="rotate(-10 300 310)">
        <path d="M172 168 H416 L486 246 V452 Q486 478 460 478 H172 Q144 478 144 450 V196 Q144 168 172 168 Z" fill="none" stroke="currentColor" stroke-width="6"/>
        <circle cx="424" cy="220" r="16" fill="var(--acc)"/>
        <path d="M424 204 Q472 136 526 132" fill="none" stroke="var(--acc)" stroke-width="5"/>
        <path d="M196 258 H392 M196 306 H350 M196 354 H376" stroke="currentColor" stroke-width="4" opacity=".55"/>
        <path d="M206 412 Q262 380 304 416 Q342 448 398 402" fill="none" stroke="var(--acc)" stroke-width="7"/>
        <text x="332" y="468" text-anchor="middle" font-family="Estedad" font-weight="900" font-size="38" fill="var(--acc)">قیمت؟</text>
      </g>
      <path d="M86 492 Q170 548 268 512" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="2 12"/>
      <g opacity=".5" fill="currentColor"><circle cx="86" cy="100" r="4"/><circle cx="110" cy="100" r="4"/><circle cx="134" cy="100" r="4"/><circle cx="86" cy="124" r="4"/><circle cx="110" cy="124" r="4"/><circle cx="134" cy="124" r="4"/></g>
    </g>`,
  loop: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <path d="M462 226 A186 186 0 1 0 492 356" fill="none" stroke="currentColor" stroke-width="8"/>
      <path d="M446 174 L464 232 L406 238" fill="none" stroke="currentColor" stroke-width="8"/>
      <path d="M492 356 L442 344 L462 402" fill="none" stroke="var(--acc)" stroke-width="8"/>
      <g transform="rotate(-6 300 300)">
        <rect x="188" y="190" width="210" height="216" fill="none" stroke="currentColor" stroke-width="5"/>
        <path d="M222 238 H364 M222 276 H364 M222 314 H306" stroke="currentColor" stroke-width="4" opacity=".55"/>
        <path d="M222 356 Q262 332 296 360 Q326 384 366 350" fill="none" stroke="var(--acc)" stroke-width="6"/>
      </g>
      <path d="M424 446 Q350 506 262 486" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="2 12"/>
      <path d="M278 472 L258 486 L280 502" fill="none" stroke="var(--acc)" stroke-width="5"/>
    </g>`,
  tally: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <g transform="rotate(5 300 300)">
        <rect x="164" y="98" width="280" height="400" fill="none" stroke="currentColor" stroke-width="6"/>
        <rect x="238" y="72" width="132" height="48" fill="none" stroke="currentColor" stroke-width="5"/>
        ${[0, 1, 2, 3].map((r) => `<path d="M202 ${190 + r * 68} H406" stroke="currentColor" stroke-width="3" opacity=".55"/><path d="M218 ${172 + r * 68} V${206 + r * 68} M246 ${170 + r * 68} V${208 + r * 68} M274 ${172 + r * 68} V${206 + r * 68} M302 ${170 + r * 68} V${208 + r * 68} M330 ${174 + r * 68} L362 ${206 + r * 68}" stroke="${r === 2 ? 'var(--acc)' : 'currentColor'}" stroke-width="5"/>`).join('')}
      </g>
      <g transform="rotate(-8 474 398)">
        <path d="M424 358 L510 342 L540 452 L454 468 Z" fill="none" stroke="var(--acc)" stroke-width="5"/>
        <path d="M448 396 L506 386 M456 426 L500 418" stroke="var(--acc)" stroke-width="4"/>
      </g>
      <path d="M74 462 Q148 522 238 490" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="2 12"/>
      <g opacity=".5" fill="currentColor"><circle cx="88" cy="96" r="4"/><circle cx="112" cy="96" r="4"/><circle cx="136" cy="96" r="4"/><circle cx="88" cy="120" r="4"/><circle cx="112" cy="120" r="4"/><circle cx="136" cy="120" r="4"/></g>
    </g>`,
  notes: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <path d="M128 170 Q128 130 170 130 H414 L478 194 V476 Q478 500 452 500 H170 Q128 500 128 458 Z" fill="none" stroke="currentColor" stroke-width="6"/>
      <path d="M414 130 V194 H478" fill="none" stroke="currentColor" stroke-width="5"/>
      <path d="M180 242 H404 M180 286 H366 M180 330 H398" stroke="currentColor" stroke-width="4" opacity=".55"/>
      <g transform="rotate(-7 240 410)"><rect x="168" y="368" width="150" height="92" fill="none" stroke="var(--acc)" stroke-width="6"/><path d="M190 396 H298 M190 420 H272" stroke="var(--acc)" stroke-width="4"/></g>
      <g transform="rotate(8 360 398)"><rect x="312" y="360" width="132" height="82" fill="none" stroke="currentColor" stroke-width="4"/><path d="M332 386 H420 M332 410 H400" stroke="currentColor" stroke-width="3.5" opacity=".65"/></g>
      <path d="M76 420 Q128 492 222 466" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="2 12"/>
      <g opacity=".5" fill="currentColor"><circle cx="482" cy="288" r="4"/><circle cx="506" cy="288" r="4"/><circle cx="530" cy="288" r="4"/><circle cx="482" cy="312" r="4"/><circle cx="506" cy="312" r="4"/><circle cx="530" cy="312" r="4"/></g>
    </g>`,
  phone: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <path d="M170 132 Q230 104 292 132 L356 268 Q376 318 330 344 L286 368 Q260 382 236 356 Q196 308 180 258 Q164 206 170 132 Z" fill="none" stroke="currentColor" stroke-width="6"/>
      <path d="M358 168 Q486 172 500 292 Q510 390 412 422" fill="none" stroke="var(--acc)" stroke-width="6" stroke-dasharray="8 12"/>
      <path d="M380 406 L412 426 L438 392" fill="none" stroke="var(--acc)" stroke-width="6"/>
      <circle cx="422" cy="284" r="70" fill="none" stroke="currentColor" stroke-width="5"/>
      <text x="422" y="316" text-anchor="middle" font-family="Estedad" font-weight="900" font-size="92" fill="var(--acc)">؟</text>
      <path d="M104 486 Q190 548 300 518" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="2 12"/>
      <g opacity=".5" fill="currentColor"><circle cx="112" cy="112" r="4"/><circle cx="136" cy="112" r="4"/><circle cx="160" cy="112" r="4"/><circle cx="112" cy="136" r="4"/><circle cx="136" cy="136" r="4"/><circle cx="160" cy="136" r="4"/></g>
    </g>`,
  shift: (ep) => { const t = parseSceneTime(ep); return `
    <g stroke-linecap="round" stroke-linejoin="round">
      <circle cx="300" cy="300" r="176" fill="none" stroke="currentColor" stroke-width="6"/>
      <circle cx="300" cy="300" r="140" fill="none" stroke="currentColor" stroke-width="3" stroke-dasharray="3 14" opacity=".6"/>
      <g transform="rotate(${t.hourRot} 300 300)"><path d="M300 300 L300 190" stroke="var(--acc)" stroke-width="9"/></g>
      <g transform="rotate(${t.minuteRot} 300 300)"><path d="M300 300 L300 200" stroke="currentColor" stroke-width="7"/></g>
      <circle cx="300" cy="300" r="13" fill="var(--acc)"/>
      <path d="M116 172 Q76 254 116 342" fill="none" stroke="var(--acc)" stroke-width="6"/>
      <path d="M98 324 L116 346 L136 322" fill="none" stroke="var(--acc)" stroke-width="6"/>
      <path d="M484 448 Q530 366 488 282" fill="none" stroke="var(--acc)" stroke-width="6"/>
      <path d="M506 300 L488 278 L468 302" fill="none" stroke="var(--acc)" stroke-width="6"/>
      <g transform="rotate(-8 116 478)"><path d="M48 448 L188 438 L196 512 L56 522 Z" fill="none" stroke="currentColor" stroke-width="5"/><path d="M74 472 H164 M74 494 H142" stroke="currentColor" stroke-width="4" opacity=".6"/></g>
      <g transform="rotate(7 478 122)"><path d="M410 86 L544 96 L538 168 L404 158 Z" fill="none" stroke="currentColor" stroke-width="5"/><path d="M432 112 H510 M432 134 H490" stroke="currentColor" stroke-width="4" opacity=".6"/></g>
    </g>`; },
  sign: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <g transform="rotate(-4 300 290)">
        <path d="M150 112 H450 V454 H150 Z" fill="none" stroke="currentColor" stroke-width="6"/>
        <path d="M190 176 H410 M190 224 H366 M190 272 H398" stroke="currentColor" stroke-width="4" opacity=".55"/>
        <path d="M196 392 Q238 332 278 374 Q316 414 352 350 Q376 310 410 358" fill="none" stroke="var(--acc)" stroke-width="8"/>
        <path d="M194 420 H410" stroke="currentColor" stroke-width="3" stroke-dasharray="2 10"/>
      </g>
      <g transform="rotate(22 468 358)">
        <path d="M448 300 L486 310 L472 446 L454 478 L440 444 Z" fill="none" stroke="currentColor" stroke-width="5"/>
        <path d="M448 300 L464 260 L486 310" fill="var(--acc)" stroke="none"/>
      </g>
      <circle cx="444" cy="462" r="48" fill="none" stroke="var(--acc)" stroke-width="6"/>
      <path d="M422 462 L440 480 L470 444" fill="none" stroke="var(--acc)" stroke-width="6"/>
      <g opacity=".5" fill="currentColor"><circle cx="94" cy="104" r="4"/><circle cx="118" cy="104" r="4"/><circle cx="142" cy="104" r="4"/><circle cx="94" cy="128" r="4"/><circle cx="118" cy="128" r="4"/><circle cx="142" cy="128" r="4"/></g>
    </g>`,
  filephone: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <rect x="354" y="84" width="176" height="318" rx="26" fill="none" stroke="currentColor" stroke-width="6"/>
      <path d="M398 118 H486 M398 348 H486" stroke="currentColor" stroke-width="4" opacity=".55"/>
      <rect x="386" y="158" width="112" height="88" fill="none" stroke="var(--acc)" stroke-width="5"/>
      <circle cx="420" cy="188" r="10" fill="var(--acc)"/>
      <path d="M392 230 L428 202 L462 230 L488 208" fill="none" stroke="var(--acc)" stroke-width="4"/>
      <path d="M398 282 H486 M398 310 H462" stroke="currentColor" stroke-width="4" opacity=".55"/>
      <path d="M336 246 C268 244 234 278 204 342" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="9 11"/>
      <path d="M190 320 L202 346 L230 336" fill="none" stroke="var(--acc)" stroke-width="5"/>
      <g transform="rotate(-7 196 368)">
        <path d="M92 342 H226 L258 376 V482 H92 Z" fill="none" stroke="currentColor" stroke-width="6"/>
        <path d="M226 342 V378 H258" fill="none" stroke="currentColor" stroke-width="5"/>
        <path d="M124 410 H224 M124 440 H200" stroke="currentColor" stroke-width="4" opacity=".55"/>
      </g>
      <g opacity=".5" fill="currentColor"><circle cx="82" cy="100" r="4"/><circle cx="106" cy="100" r="4"/><circle cx="130" cy="100" r="4"/><circle cx="82" cy="124" r="4"/><circle cx="106" cy="124" r="4"/><circle cx="130" cy="124" r="4"/></g>
    </g>`,
  record: () => `
    <g stroke-linecap="round" stroke-linejoin="round">
      <path d="M134 134 Q134 96 178 96 H422 L486 162 V470 Q486 502 456 502 H170 Q134 502 134 464 Z" fill="none" stroke="currentColor" stroke-width="6"/>
      <path d="M422 96 V162 H486" fill="none" stroke="currentColor" stroke-width="5"/>
      <path d="M188 214 H422 M188 260 H386" stroke="currentColor" stroke-width="4" opacity=".55"/>
      <path d="M198 330 H430 M198 388 H430 M198 446 H386" stroke="currentColor" stroke-width="3" opacity=".25"/>
      ${[0, 1, 2, 3].map((i) => `<circle cx="${216 + i * 62}" cy="${330 + (i % 2) * 58}" r="9" fill="${i === 2 ? 'var(--acc)' : 'currentColor'}"/>`).join('')}
      <path d="M216 330 L278 330 L340 388 L402 388" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="7 9"/>
      <path d="M88 472 Q154 542 250 510" fill="none" stroke="var(--acc)" stroke-width="5" stroke-dasharray="2 12"/>
      <g opacity=".5" fill="currentColor"><circle cx="474" cy="390" r="4"/><circle cx="498" cy="390" r="4"/><circle cx="522" cy="390" r="4"/><circle cx="474" cy="414" r="4"/><circle cx="498" cy="414" r="4"/><circle cx="522" cy="414" r="4"/></g>
    </g>`,
};

const svgWrap = (inner) => `<svg viewBox="0 0 600 600" xmlns="http://www.w3.org/2000/svg" fill="none"><defs><filter id="rough" x="-10%" y="-10%" width="120%" height="120%"><feTurbulence type="fractalNoise" baseFrequency="0.032" numOctaves="2" seed="7" result="n"/><feDisplacementMap in="SourceGraphic" in2="n" scale="5" xChannelSelector="R" yChannelSelector="G"/></filter></defs><g filter="url(#rough)">${inner}</g></svg>`;

/* ------------------------------ frame + evidence helpers ------------------------------ */

const Z_CLASS = ['z-paper', 'z-scene', 'z-paper', 'z-paper', 'z-paper', 'z-cost', 'z-paper', 'z-paper', 'z-bench', 'z-close'];
const Z_PAGE = ['z-cover', 'z-scene', 'z-ev', 'z-cmp', 'z-root', 'z-cost', 'z-rule', 'z-mv', 'z-bench', 'z-close'];

const ROOT_DIR = path.resolve(__dirname, '../../..');
const imgUrl = (rel) => fileUrl(path.join(ROOT_DIR, rel));
// Editorial assignment matrix (docs/creative-redesign/08-editorial-layout-system.md §6)
const VARIANTS = {
  'cr-001-version': { cov: 'E', sc: 'A', ev: 'D', cm: 'B', rt: 'A', ct: 'A', rl: 'A', lg: 'A', bn: 'A', cl: 'B' },
  'cr-002-impression': { cov: 'C', sc: 'C', ev: 'E', cm: 'A', rt: 'C', ct: 'B', rl: 'B', lg: 'C', bn: 'B', cl: 'C' },
  'cr-003-urgent': { cov: 'B', sc: 'D', ev: 'B', cm: 'D', rt: 'B', ct: 'D', rl: 'C', lg: 'B', bn: 'C', cl: 'A' },
  'cr-004-shade': { cov: 'C', sc: 'B', ev: 'C', cm: 'A', rt: 'A', ct: 'C', rl: 'D', lg: 'A', bn: 'B', cl: 'D' },
  'cr-005-release': { cov: 'A', sc: 'A', ev: 'E', cm: 'B', rt: 'C', ct: 'A', rl: 'B', lg: 'C', bn: 'A', cl: 'B' },
  'cr-006-delivery': { cov: 'D', sc: 'C', ev: 'A', cm: 'C', rt: 'B', ct: 'B', rl: 'A', lg: 'D', bn: 'D', cl: 'C' },
  'cr-007-invoice': { cov: 'A', sc: 'B', ev: 'B', cm: 'A', rt: 'A', ct: 'D', rl: 'C', lg: 'A', bn: 'B', cl: 'A' },
  'cr-008-stock': { cov: 'C', sc: 'D', ev: 'E', cm: 'D', rt: 'C', ct: 'C', rl: 'A', lg: 'B', bn: 'C', cl: 'D' },
  'cr-009-equipment': { cov: 'B', sc: 'A', ev: 'C', cm: 'B', rt: 'B', ct: 'A', rl: 'D', lg: 'A', bn: 'A', cl: 'C' },
  'cr-010-price': { cov: 'D', sc: 'C', ev: 'D', cm: 'A', rt: 'A', ct: 'B', rl: 'B', lg: 'D', bn: 'B', cl: 'B' },
  'cr-011-rework': { cov: 'E', sc: 'B', ev: 'A', cm: 'C', rt: 'C', ct: 'D', rl: 'A', lg: 'C', bn: 'C', cl: 'A' },
  'cr-012-count': { cov: 'A', sc: 'D', ev: 'B', cm: 'A', rt: 'B', ct: 'A', rl: 'C', lg: 'B', bn: 'A', cl: 'D' },
  'cr-013-newtech': { cov: 'C', sc: 'A', ev: 'D', cm: 'B', rt: 'A', ct: 'C', rl: 'D', lg: 'A', bn: 'B', cl: 'C' },
  'cr-014-status': { cov: 'D', sc: 'B', ev: 'A', cm: 'A', rt: 'C', ct: 'B', rl: 'A', lg: 'C', bn: 'D', cl: 'A' },
  'cr-015-shift': { cov: 'B', sc: 'D', ev: 'C', cm: 'D', rt: 'B', ct: 'A', rl: 'B', lg: 'B', bn: 'C', cl: 'B' },
  'cr-016-signature': { cov: 'A', sc: 'C', ev: 'E', cm: 'C', rt: 'A', ct: 'C', rl: 'D', lg: 'D', bn: 'A', cl: 'D' },
  'cr-017-files': { cov: 'D', sc: 'B', ev: 'D', cm: 'B', rt: 'C', ct: 'B', rl: 'C', lg: 'A', bn: 'B', cl: 'B' },
  'cr-018-finale': { cov: 'E', sc: 'A', ev: 'B', cm: 'A', rt: 'A', ct: 'A', rl: 'A', lg: 'C', bn: 'C', cl: 'D' },
};
const EP_IMAGE = {
  'cr-002-impression': { src: 'docs/creative-redesign/3d-specimens/illustrative-arch-hero-paper.jpg', cap: 'شماتیک قوس — نمایشی' },
  'cr-004-shade': { src: 'docs/creative-redesign/3d-specimens/illustrative-crown-still-life-paper.jpg', cap: 'کراون و اباتمنت — شماتیک' },
  'cr-008-stock': { src: 'Morvariz-Content-Studio/02-Raw-Captures/raw/desktop-17-inventory-top.png', cap: 'نمای انبار — دادهٔ نمایشی' },
  'cr-013-newtech': { src: 'deploy/windows/stage/frontend/landing/case-detail.png', cap: 'نمای پرونده — دادهٔ نمایشی' },
};
const topicOf = (slug) => slug.replace(/^cr-\d+-/, '');
const PHOTO_COVER = {
  'cr-001-version': { src: 'docs/creative-v4/photos-src/pexels-7788367.jpg', cap: 'عکس تصویری — میز کار اسکن و طراحی' },
  'cr-002-impression': { src: 'docs/creative-v4/photos-src/pexels-7788360.jpg', cap: 'عکس تصویری — قالب‌گیری در لابراتوار' },
  'cr-004-shade': { src: 'docs/creative-v4/photos-src/pexels-7788511.jpg', cap: 'عکس تصویری — انتخاب و پرداخت رنگ' },
  'cr-006-delivery': { src: 'docs/creative-v4/photos-src/pexels-7788500.jpg', cap: 'عکس تصویری — تحویل مدل به دست' },
  'cr-008-stock': { src: 'docs/creative-v4/photos-src/pexels-7788364.jpg', cap: 'عکس تصویری — مواد اولیهٔ انبار' },
  'cr-009-equipment': { src: 'docs/creative-v4/photos-src/pexels-7788498.jpg', cap: 'عکس تصویری — ماشین فرز در حال کار' },
  'cr-011-rework': { src: 'docs/creative-v4/photos-src/pexels-7788504.jpg', cap: 'عکس تصویری — بازبینی دستی در میز کار' },
  'cr-012-count': { src: 'docs/creative-v4/photos-src/pexels-7788505.jpg', cap: 'عکس تصویری — مواد و اقلام روی میز' },
  'cr-013-newtech': { src: 'docs/creative-v4/photos-src/pexels-7788363.jpg', cap: 'عکس تصویری — تکنسین لابراتوار' },
  'cr-014-status': { src: 'docs/creative-v4/photos-src/pexels-7788368.jpg', cap: 'عکس تصویری — طراحی دیجیتال روی مانیتور' },
  'cr-015-shift': { src: 'docs/creative-v4/photos-src/pexels-7788506.jpg', cap: 'عکس تصویری — کار شبانه روی میز' },
  'cr-017-files': { src: 'docs/creative-v4/photos-src/pexels-7788371.jpg', cap: 'عکس تصویری — اسکن سه‌بعدی در نور' },
  'cr-018-finale': { src: 'docs/creative-v4/photos-src/pexels-7788503.jpg', cap: 'عکس تصویری — میزهای کار لابراتوار' },
  'cr-003-urgent': { src: 'docs/creative-v4/photos-src/pexels-7788369.jpg', cap: 'عکس تصویری — قالب‌گیری در نور کم' },
  'cr-005-release': { src: 'docs/creative-v4/photos-src/pexels-7788508.jpg', cap: 'عکس تصویری — پرداخت و بازبینی نهایی' },
  'cr-007-invoice': { src: 'docs/creative-v4/photos-src/pexels-7788509.jpg', cap: 'عکس تصویری — میز کار و اقلام' },
  'cr-010-price': { src: 'docs/creative-v4/photos-src/pexels-7788495.jpg', cap: 'عکس تصویری — کورهٔ لابراتوار' },
  'cr-016-signature': { src: 'docs/creative-v4/photos-src/pexels-7788510.jpg', cap: 'عکس تصویری — بررسی نهایی روی میز' },
};
const PHOTO_INSETS = {
  'cr-001-version': { src: 'deploy/windows/stage/frontend/landing/case-detail.png', cap: 'نمای پرونده — دادهٔ نمایشی' },
  'cr-005-release': { src: 'Morvariz-Content-Studio/02-Raw-Captures/raw/derived/crop-quality-release-2.png', cap: 'کارت آمادگی ترخیص — دادهٔ نمایشی' },
  'cr-006-delivery': { src: 'Morvariz-Content-Studio/02-Raw-Captures/raw/derived/crop-shipments-tall.png', cap: 'نمای ارسال‌ها — دادهٔ نمایشی' },
  'cr-008-stock': { src: 'Morvariz-Content-Studio/02-Raw-Captures/raw/desktop-17-inventory-top.png', cap: 'نمای انبار — دادهٔ نمایشی' },
  'cr-012-count': { src: 'docs/evidence/smart-inventory-material-traceability/screenshots/inventory-count-variance-en.png', cap: 'شمارش و اختلاف انبار — دادهٔ نمایشی' },
  'cr-014-status': { src: 'deploy/windows/stage/frontend/landing/dentist-portal.png', cap: 'نمای پورتال کلینیک — دادهٔ نمایشی' },
  'cr-002-impression': { src: 'docs/creative-v4/photos-src/pexels-7788360.jpg', cap: 'عکس تصویری — قالب‌گیری' },
  'cr-009-equipment': { src: 'docs/creative-v4/photos-src/pexels-7788502.jpg', cap: 'عکس تصویری — کورهٔ لابراتوار' },
  'cr-011-rework': { src: 'docs/creative-v4/photos-src/pexels-7788508.jpg', cap: 'عکس تصویری — پرداخت سرامیکی' },
  'cr-012-count': { src: 'docs/creative-v4/photos-src/pexels-7788505.jpg', cap: 'عکس تصویری — مواد و اقلام روی میز' },
  'cr-016-signature': { src: 'docs/creative-v4/photos-src/pexels-7788510.jpg', cap: 'عکس تصویری — بررسی نهایی روی میز' },
  'cr-013-newtech': { src: 'docs/creative-v4/photos-src/pexels-7788363.jpg', cap: 'عکس تصویری — تکنسین' },
  'cr-015-shift': { src: 'docs/creative-v4/photos-src/pexels-7788506.jpg', cap: 'عکس تصویری — میز کار شبانه' },
  'cr-017-files': { src: 'docs/creative-v4/photos-src/pexels-7788367.jpg', cap: 'عکس تصویری — اسکن و طراحی دیجیتال' },
  'cr-018-finale': { src: 'docs/creative-v4/photos-src/pexels-7788503.jpg', cap: 'عکس تصویری — میزهای کار' },
};

function frame(ep, page, _theme, body, _opts = {}) {
  const vol = ep._vol ?? { name: 'اول', color: ep.accent ?? '#E4491F', fg: '#FBF3E4', text: '#A62B0C', onDark: '#E4491F' };
  return `<div class="slide ${Z_CLASS[page - 1]} ${Z_PAGE[page - 1]}" style="--acc:${vol.color};--acc-fg:${vol.fg};--acc-text:${vol.text};--acc-on-dark:${vol.onDark}">
    <div class="rail-top">
      <div class="mastword">MORVARIZ</div>
      <div class="case-tag">دفتر ${vol.name}</div>
    </div>
    <div class="content">${body}</div>
  </div>`;
}

function evidenceVisual(e) {
  const visual = e?.visual;
  if (visual === 'none') return '';
  if (visual === 'steps') {
    const steps = Array.isArray(e.steps) ? e.steps : [];
    return `<div class="mini-ship">${steps.map((label, i) => `<div class="ship-step ${i < 2 ? 'done' : i === 2 ? 'missing' : ''}">${label}</div>`).join('')}</div>`;
  }
  if (visual === 'chatrows') {
    return e.rows.map((r) => `<div class="chatline"><span class="t">${r.k}</span><span class="b">${r.v}</span></div>`).join('');
  }
  if (visual === 'quote') {
    return `<div class="mini-order">${e.rows.map((r) => `<div class="order-cell${/شفاهی|نامعلوم/.test(r.v) ? ' empty' : ''}"><span>${r.k}</span><b>${r.v}</b></div>`).join('')}</div>`;
  }
  if (visual === 'chat') {
    return e.rows.map((r, i, arr) => `<div class="chatline${i === arr.length - 1 ? ' hot' : ''}"><span class="t">${r.k}</span><span class="b">${r.v}</span></div>`).join('');
  }
  if (visual === 'scan') {
    return `<div class="mini-scan">
      <svg viewBox="0 0 300 160" fill="none">
        <path d="M36 132 C32 78 70 30 150 28 C230 26 270 78 264 132 C256 148 236 150 224 132 C206 108 192 92 150 92 C108 92 94 108 76 132 C64 150 44 148 36 132 Z" stroke="#10151a" stroke-width="4"/>
        <path d="M76 130 C74 90 104 56 150 54 C196 52 226 90 224 130" stroke="#10151a" stroke-width="2.5" stroke-dasharray="3 7" opacity=".55"/>
        <path d="M70 122 C56 136 58 162 84 166 C106 170 120 146 112 124" stroke="var(--acc)" stroke-width="5" stroke-dasharray="6 6"/>
        <circle cx="86" cy="144" r="24" stroke="var(--acc)" stroke-width="3"/>
        <path d="M104 162 L126 184" stroke="var(--acc)" stroke-width="5"/>
      </svg>
      <div class="lab">پوشش قوس کامل نیست<br><span style="font-weight:400;font-size:19px;color:#5E665F">ناحیهٔ مشخص‌شده باید قبل از تولید بررسی شود</span></div>
    </div>`;
  }
  if (visual === 'shades') {
    return `<div class="mini-shades">
      ${[['A1', '#F3E6CF'], ['A2', '#EFD8B2'], ['A3', '#E7C796'], ['B1', '#D9B27E'], ['B2', '#C99B66']].map(([l, c]) => `<div class="shade-tab ${l === 'A2' ? 'hot' : ''}"><i style="background:${c}"></i>${l}</div>`).join('')}
    </div>`;
  }
  if (visual === 'gauge') {
    return `<div class="mini-gauge">
      <svg viewBox="0 0 220 160" fill="none">
        <circle cx="90" cy="86" r="58" stroke="rgba(16,21,26,.18)" stroke-width="14"/>
        <circle cx="90" cy="86" r="58" stroke="var(--acc)" stroke-width="14" stroke-dasharray="319 365" transform="rotate(-90 90 86)"/>
        <text x="90" y="96" text-anchor="middle" font-family="Estedad" font-weight="900" font-size="34" fill="#10151a">۷/۸</text>
        <path d="M166 76 L208 150 H124 Z" fill="#F7D8CD" stroke="#B43A1A" stroke-width="4"/>
        <path d="M166 104 V126" stroke="#B43A1A" stroke-width="6"/><circle cx="166" cy="138" r="3" fill="#B43A1A"/>
      </svg>
      <div class="gtext">۷ بررسی تأیید<br><span style="color:#B43A1A">۱ هشدار باز — پنهان نمی‌شود</span></div>
    </div>`;
  }
  if (visual === 'order') {
    return `<div class="mini-order">
      <div class="order-cell empty"><span>نسخهٔ تأییدشده</span><b>ندارد</b></div>
      <div class="order-cell empty"><span>رنگ و فرم</span><b>«همان قبلی»</b></div>
      <div class="order-cell empty"><span>سؤال‌های فایل</span><b>بی‌جواب</b></div>
      <div class="order-cell empty"><span>تحویل‌گیرنده</span><b>«یک نفر»</b></div>
    </div>`;
  }
  if (visual === 'shipping') {
    return `<div class="mini-ship">
      <div class="ship-step done">پیش‌نویس</div>
      <div class="ship-step done">آماده</div>
      <div class="ship-step missing">تحویل به حامل؟</div>
      <div class="ship-step">تحویل</div>
    </div>`;
  }
  if (visual === 'invoice') {
    return `<div class="mini-invoice">
      <div class="inv"><b>صورت‌حساب صادرشده</b><i></i><i></i><i></i></div>
      <div class="inv hot"><b>جدول دستی</b><i></i><i></i><i></i></div>
      <div class="inv"><b>پیش‌بینی دریافت</b><i></i><i style="width:36%"></i><i style="width:70%"></i></div>
    </div>`;
  }
  if (visual === 'stock') {
    return `<div class="mini-stock"><div class="barcode"></div><div class="tagbox">LOT / DEMO-08</div></div>`;
  }
  return '';
}

/* ------------------------------ 10 scenes ------------------------------ */

function coverSlide(ep) {
  const v = ep._var;
  const eyebrow = `<div class="eyebrow"><i></i>${ep.genre.fa} · پروندهٔ ${ep.caseNo}</div>`;
  const title = `<h1 class="cover-title">${ep.coverTitle}</h1>`;
  const hook = `<p class="cover-hook">${ep.coverHook}</p>`;
  const artIndex = `<div class="art-index">۱۰ شاهد مصور</div>`;
  const artCap = `<div class="art-cap">سند مصور · دادهٔ نمایشی</div>`;
  const artSvg = svgWrap(motif[ep.motif](ep));
  const factSheet = `<div class="fact-sheet">
            <div class="fhead"><span>پروندهٔ ${ep.caseNo}</span><span class="mono">${ep.caseNo}</span></div>
            <div class="row"><span>ژانر</span><b>${ep.genre.fa}</b></div>
            <div class="row"><span>سندها</span><b>۱۰ اسلاید · ۱۰ شاهد</b></div>
            <div class="row"><span>وضعیت</span><b>سناریوی نمایشی</b></div>
            <div class="row"><span>سری</span><b>MORVARIZ</b></div>
          </div>
          <div class="stamp cover-stamp">${ep.coverStamp}</div>`;
  const artBox = `<div class="cover-art">${artIndex}${artSvg}${artCap}</div>`;
  const photoCover = PHOTO_COVER[ep.slug];
  if (photoCover) {
    return frame(ep, 1, 'dark', `
    <div class="cover cov-photo">
      <div class="content-z">${eyebrow}${title}${hook}</div>
      <figure class="cover-photofig content-z"><img src="${imgUrl(photoCover.src)}" alt="${photoCover.cap}"><figcaption>${photoCover.cap}</figcaption></figure>
    </div>`, { grid: true });
  }
  if (v.cov === 'B') {
    return frame(ep, 1, 'dark', `
    <div class="cover cov-b">
      <div class="cover-ghost">${ep.caseNo}</div>
      <div class="content-z">${eyebrow}${title}${hook}</div>
      <div class="cover-art content-z">${artIndex}${artSvg}${artCap}</div>
      <div class="content-z" style="margin-top:18px">${factSheet}</div>
    </div>`, { grid: true });
  }
  if (v.cov === 'C') {
    const img = EP_IMAGE[ep.slug];
    const visual = img ? `<img src="${imgUrl(img.src)}" alt="${img.cap}">` : artSvg;
    return frame(ep, 1, 'dark', `
    <div class="cover cov-c">
      <div class="content-z">${eyebrow}${title}${hook}</div>
      <div class="cover-art">${artIndex}${visual}${artCap}</div>
    </div>`, { grid: true });
  }
  if (v.cov === 'D') {
    return frame(ep, 1, 'dark', `
    <div class="cover">
      <div class="cov-d-band content-z">${eyebrow}${title}</div>
      <div class="content-z" style="margin-top:26px">${hook}</div>
      <div class="cover-bottom content-z">
        ${artBox}
        <div class="cover-facts">${factSheet}</div>
      </div>
    </div>`, { grid: true });
  }
  if (v.cov === 'E') {
    const stations = ['پذیرش', 'طراحی', 'تولید', 'کیفیت', 'تحویل', 'مالی'];
    return frame(ep, 1, 'dark', `
    <div class="cover cov-e">
      <div class="cover-ghost">${ep.caseNo}</div>
      <div class="content-z">${eyebrow}${title}${hook}</div>
      <div class="cover-bottom content-z">
        ${artBox}
        <div class="cover-facts">${factSheet}</div>
      </div>
      <div class="cov-e-strip content-z">${stations.map((s, i) => `<div class="st ${i === 2 ? 'on' : ''}">${s}</div>`).join('')}</div>
    </div>`, { grid: true });
  }
  return frame(ep, 1, 'dark', `
    <div class="cover">
      <div class="cover-ghost">${ep.caseNo}</div>
      <div class="content-z">
        ${eyebrow}
        ${title}
        ${hook}
      </div>
      <div class="cover-bottom content-z">
        ${artBox}
        <div class="cover-facts">${factSheet}</div>
      </div>
    </div>`, { grid: true });
}

function sceneSlide(ep) {
  const s = ep.scene;
  const t = parseSceneTime(ep);
  return frame(ep, 2, 'teal', `
    <div class="scene sc-${ep._var.sc.toLowerCase()}">
      <div class="scene-top">
        <div>
          <div class="kicker">${s.kicker}</div>
          <div class="scene-time">${s.time}</div>
          <div class="scene-place">${s.place}</div>
        </div>
      </div>
      <p class="scene-lead">${s.lead}</p>
      <div class="scene-lines">
        ${s.lines.map((l) => `<div class="qstrip">${l.who ? `<span class="who">${l.who}</span>` : '<span class="who">▸</span>'}<span>${l.text}</span></div>`).join('')}
      </div>
    </div>`);
}

function evidenceSlide(ep) {
  const e = ep.evidence;
  return frame(ep, 3, 'desk', `
    <div class="ev ev-${ep._var.ev.toLowerCase()}">
      <div class="ev-head">
        <div class="kicker">${e.tag}</div>
        <div class="stamp">${e.stamp}</div>
      </div>
      <div class="ev-wrap">
        <div class="sheet ev-sheet">
          <div class="tape" style="right:64px;top:-16px;transform:rotate(-3deg)"></div>
          <div class="tape" style="left:64px;top:-14px;transform:rotate(4deg)"></div>
          <div class="shead">
            <div><div class="etitle">${e.title}</div><div class="esub">${e.subtitle}</div></div>
            <div class="code">سند ۰۱</div>
          </div>
          ${PHOTO_INSETS[ep.slug] ? `<figure class="ev-photo"><img src="${imgUrl(PHOTO_INSETS[ep.slug].src)}" alt="${PHOTO_INSETS[ep.slug].cap}"><figcaption><span>${PHOTO_INSETS[ep.slug].cap}</span><span>${ep.caseNo}</span></figcaption></figure>` : ''}
          <div class="ev-visual">${evidenceVisual(e)}</div>
          ${['chatrows', 'quote', 'chat'].includes(e.visual) ? '' : `<div class="ev-rows">
            ${e.rows.map((r) => `<div class="r"><b>${r.k}</b><span>${r.v}</span></div>`).join('')}
          </div>`}
          <div class="ev-notesrow">${e.notes.map((n, i) => `<span class="ev-note n${i + 1}">${n.text}</span>`).join('')}</div>
        </div>
      </div>
    </div>`, { grid: true });
}

function compareSlide(ep) {
  const c = ep.compare;
  const rows = c.rows;
  if (ep._var.cm === 'B') {
    return frame(ep, 4, 'dark', `
    <div class="cmp cm-b">
      <div class="kicker">${c.tag}</div>
      <div class="cmp-band-head"><span>مورد</span><span>${c.leftTitle}</span><span>${c.rightTitle}</span></div>
      ${rows.map((r) => `<div class="cmp-band"><span class="k">${r.label}</span><span class="va ${r.bad ? 'bad' : ''}">${r.a}</span><span class="vb">${r.b}</span></div>`).join('')}
      <div class="cmp-bot">
        <div class="cmp-verdict">${c.verdict}</div>
        <div class="cmp-note">${c.note}</div>
      </div>
    </div>`, { grid: true });
  }
  return frame(ep, 4, 'dark', `
    <div class="cmp cm-${ep._var.cm.toLowerCase()}">
      <div class="kicker">${c.tag}</div>
      <div class="cmp-grid">
        <div class="cmp-col left">
          <div class="cmp-ghost">${c.leftTag}</div>
          <div class="cmp-head"><span class="tag">${c.leftTag}</span><h3>${c.leftTitle}</h3></div>
          ${rows.map((r) => `<div class="cmp-row ${r.bad ? 'bad' : ''}"><span class="k">${r.label}</span><span class="v">${r.a}</span></div>`).join('')}
        </div>
        <div class="cmp-mid"><div class="thread"></div><div class="neq">≠</div></div>
        <div class="cmp-col right">
          <div class="cmp-ghost">${c.rightTag}</div>
          <div class="cmp-head"><span class="tag">${c.rightTag}</span><h3>${c.rightTitle}</h3></div>
          ${rows.map((r) => `<div class="cmp-row"><span class="k">${r.label}</span><span class="v">${r.b}</span></div>`).join('')}
        </div>
      </div>
      <div class="cmp-bot">
        <div class="cmp-verdict">${c.verdict}</div>
        <div class="cmp-note">${c.note}</div>
      </div>
    </div>`, { grid: true });
}

function rootSlide(ep) {
  const r = ep.root;
  return frame(ep, 5, 'teal', `
    <div class="root rt-${ep._var.rt.toLowerCase()}">
      <div class="kicker">${r.kicker}</div>
      <h2 class="root-statement">${r.statement}</h2>
      <div class="root-map">
        <div class="root-nodes">
          ${r.nodes.map((n, i) => `${i > 0 ? `<div class="rconn ${n.broken ? 'broken' : ''}">${n.broken ? '✕' : '←'}</div>` : ''}<div class="rnode ${n.broken ? 'broken' : ''}"><div class="n">${n.n}</div><div class="l">${n.label}</div><div class="s">${n.sub}</div></div>`).join('')}
        </div>
        <div class="break-band"><span class="bl">نقطهٔ شکست</span><span class="bt">${r.breakNote}</span></div>
      </div>
      <div class="root-verdict">${r.verdict}</div>
    </div>`, { grid: true });
}

function costSlide(ep) {
  const c = ep.cost;
  const visible = [...String(c.word).replace(/\u200c/g, '')].length;
  const wordSize = Math.min(196, Math.max(76, Math.floor(900 / (Math.max(4, visible) * 0.6))));
  return frame(ep, 6, 'ink', `
    <div class="cost ct-${ep._var.ct.toLowerCase()}">
      <div class="kicker">${c.kicker}</div>
      <div class="cost-ghost">${c.word}</div>
      <div class="cost-word" style="font-size:${wordSize}px !important;${String(c.word).includes('‌') ? "font-family:'Estedad',sans-serif !important;font-weight:900 !important;" : ''}">${c.word}</div>
      <div class="cost-rule"></div>
      <div class="cost-grid">
        <p class="cost-lead">${c.lead}</p>
        <div class="cost-impacts">
          ${c.impacts.map((t) => `<div class="imp"><span class="dot"></span><span>${t}</span></div>`).join('')}
        </div>
      </div>
      <div class="halftone"></div>
      <div class="cost-note">${c.note}</div>
    </div>`, { grid: false });
}

function ruleSlide(ep) {
  const r = ep.rule;
  return frame(ep, 7, 'bone', `
    <div class="rule rl-${ep._var.rl.toLowerCase()}">
      <div class="rule-top">
        <div class="kicker">${r.label}</div>
        <div class="stamp-ink">قاعدهٔ ثابت</div>
      </div>
      <h2 class="rule-statement">${r.statement}</h2>
      <div class="rule-points">
        ${r.points.map((p, i) => `<div class="rule-point"><div class="num">${fa(String(i + 1).padStart(2, '0'))}</div><div class="pt">${p.title}</div><div class="pd">${p.text}</div></div>`).join('')}
      </div>
      <div class="rule-foot"><span>مجموعهٔ موروریز · قاعدهٔ میز کار</span><b>MORVARIZ</b></div>
    </div>`);
}

function morvarizSlide(ep) {
  const m = ep.morvariz;
  return frame(ep, 8, 'desk', `
    <div class="mv lg-${ep._var.lg.toLowerCase()}">
      <div class="mv-kicker"><span class="mvwm">MORVARIZ</span><b>/ پروندهٔ ${ep.caseNo}</b></div>
      <div class="mv-ghost">RECORD</div>
      <h2 class="mv-statement">${m.statement}</h2>
      <div class="mv-ledger">
        ${m.rows.map((r) => `<div class="mv-row"><span class="t">${r.time}</span><span class="dot"></span><span class="who">${r.who}</span><span class="txt">${r.text}</span><span class="pill">${r.tag}</span></div>`).join('')}
      </div>
      <div class="mv-footer">${m.footer}</div>
    </div>`, { grid: true });
}

function benchSlide(ep) {
  const b = ep.bench;
  return frame(ep, 9, 'desk', `
    <div class="bench-wrap bn-${ep._var.bn.toLowerCase()}">
      <div class="bench-side">MORVARIZ · میز کار</div>
      <div class="bench-card">
        <div class="bench-tape"></div>
        <div class="bench-punch"><i></i><i></i><i></i></div>
        <div class="kicker">${b.label}</div>
        <h2 class="bench-title">${b.title}</h2>
        <div class="bench-items">
          ${b.items.map((t) => `<div class="bench-item"><span class="box"></span><span class="bt">${t}</span></div>`).join('')}
        </div>
        <div class="bench-foot"><div class="bar"></div><span>${b.footer}</span></div>
      </div>
    </div>`, { grid: true });
}

function closingSlide(ep) {
  const c = ep.closing;
  const cl = ep._var.cl;
  const band = cl === 'B' ? `<div class="cl-band"><span class="cl-next-t">قسمت بعد</span><b>${c.next}</b></div>` : '';
  const seriesMap = cl === 'D'
    ? `<div class="series-map">${Array.from({ length: 18 }, (_, i) => `<i class="${i === ep._idx ? 'cur' : ''}">${fa(i + 1)}</i>`).join('')}</div>`
    : '';
  const bottom = cl === 'B'
    ? `<div class="close-bottom"><div class="close-brand">MORVARIZ<i>${c.foot}</i></div></div>`
    : `<div class="close-bottom">
        <div class="close-next"><span>قسمت بعد</span><b>${c.next}</b></div>
        <div class="close-brand">MORVARIZ<i>${c.foot}</i></div>
      </div>`;
  return frame(ep, 10, 'dark', `
    <div class="close cl-${cl.toLowerCase()}">
      <div class="close-ghost">MORVARIZ</div>
      <div class="kicker">پایان پرونده · ${ep.caseNo}</div>
      <div class="close-quote">${c.quote}</div>
      <div class="close-rule"></div>
      <div class="close-cta">${c.cta}</div>
      ${band}
      ${seriesMap}
      ${bottom}
    </div>`, { grid: true });
}

const scenes = [coverSlide, sceneSlide, evidenceSlide, compareSlide, rootSlide, costSlide, ruleSlide, morvarizSlide, benchSlide, closingSlide];

(async () => {
  const onlyArg = process.argv.find((a) => a.startsWith('--only='));
  const only = onlyArg ? onlyArg.slice(7).split(',').map((s) => s.trim()) : null;
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'morvariz-case-room-'));
  const browser = await chromium.launch({ channel: 'chrome', headless: true, args: ['--allow-file-access-from-files'] });
  const page = await browser.newPage({ viewport: { width: 1080, height: 1350 }, deviceScaleFactor: 1 });
  const warnings = [];
  const VOLUMES = [
    { name: 'اول', color: '#E4491F', fg: '#FBF3E4', text: '#A62B0C', onDark: '#FF7A4D' },
    { name: 'دوم', color: '#0E6B63', fg: '#FBF3E4', text: '#0B4F48', onDark: '#2FA89B' },
    { name: 'سوم', color: '#C8891B', fg: '#1B1712', text: '#7A4D0B', onDark: '#C8891B' },
  ];
  try {
    for (let epIndex = 0; epIndex < episodes.length; epIndex += 1) {
      const ep = episodes[epIndex];
      ep._vol = VOLUMES[Math.floor(epIndex / 6)] ?? VOLUMES[0];
      ep._idx = epIndex;
      ep._var = VARIANTS[ep.slug] ?? { cov: 'A', sc: 'A', ev: 'A', cm: 'A', rt: 'A', ct: 'A', rl: 'A', lg: 'A', bn: 'A', cl: 'A' };
      if (only && !only.includes(ep.slug)) continue;
      const nn = String(epIndex + 1).padStart(2, '0');
      const dir = path.join(OUT, `${nn}-${topicOf(ep.slug)}`);
      fs.rmSync(dir, { recursive: true, force: true });
      fs.mkdirSync(dir, { recursive: true });
      let sizeSum = 0;
      for (let i = 0; i < scenes.length; i += 1) {
        const html = `<!doctype html><html lang="fa" dir="rtl"><head><meta charset="utf-8"><title>${ep.slug}-${i + 1}</title><style>${css}${zineCss}</style></head><body>${scenes[i](ep)}</body></html>`;
        const htmlFile = path.join(tmpDir, `${ep.slug}-${i + 1}.html`);
        fs.writeFileSync(htmlFile, html, 'utf8');
        await page.goto(pathToFileURL(htmlFile).href, { waitUntil: 'load' });
        await page.evaluate(async () => {
          await document.fonts.ready;
          await Promise.all(Array.from(document.images).map((img) => img.complete ? Promise.resolve() : new Promise((r) => { img.addEventListener('load', r, { once: true }); img.addEventListener('error', r, { once: true }); })));
        });
        await page.waitForTimeout(140);
        const check = await page.evaluate(() => {
          const slide = document.querySelector('.slide');
          const sel = '.slide h1,.slide h2,.slide h3,.slide p,.slide .kicker,.slide .eyebrow,.slide .etitle,.slide .esub,.slide .ev-row .r,.slide .cmp-row,.slide .cmp-band,.slide .mv-row,.slide .bench-item,.slide .rule-point,.slide .scene-line,.slide .ev-note,.slide .fact-sheet .row,.slide .verdict,.slide .break-note,.slide .stamp,.slide .stamp-chip,.slide .close-quote,.slide .close-cta,.slide .cost-note,.slide .mv-footer,.slide .bench-foot span,.slide .mastword,.slide .case-tag';
          const els = [...slide.querySelectorAll(sel)];
          const rects = els.map((el) => ({ el, r: el.getBoundingClientRect(), txt: (el.textContent || '').trim().slice(0, 40) })).filter((x) => x.r.width > 0 && x.r.height > 0);
          const collisions = [];
          for (let a = 0; a < rects.length; a += 1) for (let b = a + 1; b < rects.length; b += 1) {
            const x = rects[a], y = rects[b];
            const ox = Math.min(x.r.right, y.r.right) - Math.max(x.r.left, y.r.left);
            const oy = Math.min(x.r.bottom, y.r.bottom) - Math.max(x.r.top, y.r.top);
            if (ox > 4 && oy > 4 && !x.el.contains(y.el) && !y.el.contains(x.el)) collisions.push(`"${x.txt}" x "${y.txt}" (${Math.round(ox)}x${Math.round(oy)})`);
          }
          const outside = rects.filter(({ r }) => r.left < -1 || r.top < -1 || r.right > 1081 || r.bottom > 1351).map(({ txt }) => txt);
          return { slideOverflow: slide.scrollHeight - 1350, collisions, outside };
        });
        if (check.collisions.length || check.outside.length || check.slideOverflow > 2) {
          warnings.push(`${ep.slug} slide-${String(i + 1).padStart(2, '0')} overflow=${check.slideOverflow} collisions=${check.collisions.join(' | ')} outside=${check.outside.join(' | ')}`);
        }
        const outFile = path.join(dir, `${String(i + 1).padStart(2, '0')}.jpg`);
        await page.screenshot({ path: outFile, type: 'jpeg', quality: 97, animations: 'disabled' });
        const size = Math.round(fs.statSync(outFile).size / 1024);
        sizeSum += size;
      }
      console.log(`${ep.slug}: 10 slides, ${sizeSum}KB`);
    }
  } finally {
    await browser.close();
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
  if (warnings.length) {
    console.log('\nOVERFLOW WARNINGS:');
    for (const w of warnings) console.log('  ' + w);
    process.exitCode = 2;
  }
})().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
