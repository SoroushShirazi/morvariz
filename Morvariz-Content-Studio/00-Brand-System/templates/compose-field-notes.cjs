/*
 * Morvariz Field Notes — editorial Instagram carousels (1080x1350, 4:5).
 *
 * Built after auditing anti-slop references (writing, UI/UX, design):
 * no screenshot templates, no generic SaaS cards, no gradient text, no emoji icons.
 * Each slide is a printed-notebook page: specific story, real workflow detail,
 * oversized Estedad display type, Vazirmatn body copy, custom line diagrams.
 *
 * Run: node Morvariz-Content-Studio/00-Brand-System/templates/compose-field-notes.cjs
 */
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { chromium } = require(path.resolve(__dirname, '../../../frontend/node_modules/playwright'));

const ROOT = path.resolve(__dirname, '../../..');
const OUT = path.resolve(__dirname, '../../03-Processed-Assets/posts/fa/field-notes');
const ESTEDAD = path.resolve(__dirname, '../../00-Brand-System/fonts/estedad');
const FRONT_FONTS = path.resolve(ROOT, 'frontend/public/fonts');
const ICON = pathToFileURL(path.resolve(ROOT, 'frontend/public/icons/icon-192.png')).href;

const fileUrl = (p) => pathToFileURL(p).href;
const faDigits = (value) => String(value).replace(/\d/g, (d) => '۰۱۲۳۴۵۶۷۸۹'[d]);
const fontFace = (family, weight, file) =>
  `@font-face{font-family:'${family}';font-weight:${weight};font-style:normal;src:url('${fileUrl(file)}') format('woff2');}`;

const NOISE =
  "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='220' height='220'%3E%3Cfilter id='n'%3E%3CfeTurbulence type='fractalNoise' baseFrequency='.9' numOctaves='2' stitchTiles='stitch'/%3E%3C/filter%3E%3Crect width='100%25' height='100%25' filter='url(%23n)' opacity='.5'/%3E%3C/svg%3E";

const css = `
${fontFace('Estedad', 400, path.join(ESTEDAD, 'Estedad-Regular.woff2'))}
${fontFace('Estedad', 500, path.join(ESTEDAD, 'Estedad-Medium.woff2'))}
${fontFace('Estedad', 700, path.join(ESTEDAD, 'Estedad-Bold.woff2'))}
${fontFace('Estedad', 800, path.join(ESTEDAD, 'Estedad-ExtraBold.woff2'))}
${fontFace('Estedad', 900, path.join(ESTEDAD, 'Estedad-Black.woff2'))}
${fontFace('Vazirmatn', 400, path.join(FRONT_FONTS, 'Vazirmatn-arabic-400.woff2'))}
${fontFace('Vazirmatn', 500, path.join(FRONT_FONTS, 'Vazirmatn-arabic-500.woff2'))}
${fontFace('Vazirmatn', 700, path.join(FRONT_FONTS, 'Vazirmatn-arabic-700.woff2'))}
${fontFace('Manrope', 600, path.join(FRONT_FONTS, 'Manrope-latin-600.woff2'))}
${fontFace('Manrope', 700, path.join(FRONT_FONTS, 'Manrope-latin-700.woff2'))}
${fontFace('Manrope', 800, path.join(FRONT_FONTS, 'Manrope-latin-800.woff2'))}
*{box-sizing:border-box;margin:0;padding:0}
html,body{width:1080px;height:1350px;background:#F2EDE3;color:#141413;font-family:'Vazirmatn','Estedad',sans-serif;direction:rtl;-webkit-font-smoothing:antialiased}
.slide{position:relative;width:1080px;height:1350px;padding:46px 60px 34px;display:flex;flex-direction:column;overflow:hidden;background:var(--bg);color:var(--fg)}
.paper{--bg:#F2EDE3;--fg:#141413;--muted:#6B6459;--rule:rgba(20,20,19,.22);--accent:#E2582B;--panel:#E7E0D2;--card:#FAF6EF;--shadow:rgba(20,20,19,.16)}
.paper2{--bg:#E9E2D6;--fg:#141413;--muted:#665F55;--rule:rgba(20,20,19,.22);--accent:#D64F25;--panel:#DFD6C6;--card:#F6F0E6;--shadow:rgba(20,20,19,.16)}
.teal{--bg:#0E4F52;--fg:#F5F0E6;--muted:#BBD8D6;--rule:rgba(245,240,230,.26);--accent:#F0A15C;--panel:#0A4245;--card:#135B5E;--shadow:rgba(0,0,0,.25)}
.night{--bg:#0B1B2B;--fg:#F5F0E6;--muted:#A7B8C7;--rule:rgba(245,240,230,.24);--accent:#F0724A;--panel:#11263A;--card:#132B40;--shadow:rgba(0,0,0,.3)}
.ink{--bg:#151514;--fg:#F5F0E6;--muted:#B8B1A4;--rule:rgba(245,240,230,.22);--accent:#F0724A;--panel:#232220;--card:#1F1E1C;--shadow:rgba(0,0,0,.35)}
.slide:after{content:'';position:absolute;inset:0;background-image:url("${NOISE}");background-size:220px 220px;opacity:.20;mix-blend-mode:multiply;pointer-events:none;z-index:9}
.teal:after,.night:after,.ink:after{opacity:.11;mix-blend-mode:screen}
.rail-top,.rail-bottom{position:relative;z-index:3;display:flex;align-items:center;justify-content:space-between;font-family:'Vazirmatn',sans-serif}
.rail-top{height:42px}
.brand{display:flex;align-items:center;gap:12px;font-family:'Manrope',sans-serif;font-weight:800;font-size:21px;letter-spacing:.13em}
.brand img{width:32px;height:32px;border-radius:8px;display:block}
.series{font-size:22px;font-weight:500;color:var(--muted)}
.sep{opacity:.5;margin:0 6px}
.content{position:relative;z-index:3;flex:1;display:flex;flex-direction:column;min-height:0;padding:38px 0 26px}
.rail-bottom{border-top:2px solid var(--rule);padding-top:12px;font-size:19px;color:var(--muted)}
.page{font-family:'Estedad','Vazirmatn',sans-serif;font-weight:700;letter-spacing:.04em}
.foot{font-family:'Manrope','Vazirmatn',sans-serif;font-size:17px;letter-spacing:.05em}
.kicker{display:flex;align-items:center;gap:14px;font-family:'Estedad',sans-serif;font-size:25px;font-weight:700;color:var(--accent);margin-bottom:22px}
.kicker:before{content:'';width:46px;height:5px;background:currentColor;display:block;flex:none}
.d1{font-family:'Estedad',sans-serif;font-weight:900;font-size:122px;line-height:1.1;letter-spacing:0}
.d2{font-family:'Estedad',sans-serif;font-weight:900;font-size:98px;line-height:1.14;letter-spacing:0}
.d3{font-family:'Estedad',sans-serif;font-weight:800;font-size:78px;line-height:1.24;letter-spacing:0}
.d4{font-family:'Estedad',sans-serif;font-weight:800;font-size:58px;line-height:1.32;letter-spacing:0}
.lede{font-family:'Vazirmatn',sans-serif;font-size:42px;line-height:1.72;font-weight:400}
.body{font-family:'Vazirmatn',sans-serif;font-size:38px;line-height:1.8;font-weight:400}
.note{font-family:'Vazirmatn',sans-serif;font-size:30px;line-height:1.68;color:var(--muted)}
.tiny{font-family:'Vazirmatn',sans-serif;font-size:24px;line-height:1.55;color:var(--muted)}
.accent{color:var(--accent)}
.latin{font-family:'Manrope',sans-serif;direction:ltr;unicode-bidi:isolate}
.mark{background:var(--accent);color:var(--bg);padding:0 .1em;box-decoration-break:clone;-webkit-box-decoration-break:clone}
.stamp{display:inline-block;border:4px solid var(--accent);outline:2px solid var(--accent);outline-offset:4px;color:var(--accent);padding:10px 20px 8px;font-family:'Estedad',sans-serif;font-weight:800;font-size:25px;transform:rotate(-3deg);background:transparent}
.tag{display:inline-flex;align-items:center;gap:10px;border:2px solid var(--rule);padding:6px 16px 4px;font-family:'Estedad',sans-serif;font-weight:700;font-size:23px;color:var(--muted)}
.tag.solid{border-color:var(--fg);color:var(--fg)}
.slip{position:relative;background:var(--card);border:2.5px solid var(--fg);padding:24px 28px;box-shadow:10px 12px 0 var(--shadow)}
.tape{position:absolute;width:104px;height:28px;background:#E8D9AF;border-left:2px dashed rgba(20,20,19,.18);border-right:2px dashed rgba(20,20,19,.18);opacity:.92}
.tape.dark{background:#D8D1C2}
.rule{height:2px;background:var(--rule);border:0}
.mono{font-family:'Manrope',sans-serif;direction:ltr;unicode-bidi:isolate;letter-spacing:.06em;font-weight:700}
.list-row{display:flex;align-items:baseline;gap:22px;padding:24px 0;border-bottom:2px solid var(--rule)}
.list-row:last-child{border-bottom:0}
.qmark{font-family:'Estedad',sans-serif;font-weight:900;font-size:64px;line-height:1;color:var(--accent);flex:none}
.bignum-outline{font-family:'Estedad',sans-serif;font-weight:900;line-height:.85;color:transparent;-webkit-text-stroke:3px var(--accent);letter-spacing:0}
.dot-progress{display:flex;align-items:center;gap:10px}
.dot-progress i{display:block;width:16px;height:16px;border-radius:50%;border:2.5px solid var(--rule)}
.dot-progress i.on{background:var(--accent);border-color:var(--accent);width:44px;border-radius:999px}
.cover-map{display:grid;grid-template-columns:1fr 1fr;gap:20px 54px;margin-top:auto;padding-top:20px}
.cover-map .stop{border-top:3px solid var(--fg);padding-top:16px;display:flex;gap:18px;align-items:baseline}
.cover-map .num{font-family:'Estedad',sans-serif;font-weight:900;font-size:50px;color:var(--accent);line-height:1}
.cover-map .name{font-family:'Estedad',sans-serif;font-weight:700;font-size:35px;line-height:1.2}
.cover-map .sub{font-size:24px;color:var(--muted);margin-top:4px}
.station{display:grid;grid-template-columns:1.18fr .82fr;gap:44px;align-items:center;flex:1}
.station.flip{grid-template-columns:.82fr 1.18fr}
.station .art{display:flex;align-items:center;justify-content:center}
.station .art svg{width:100%;height:auto;max-height:560px}
.ask{border-right:6px solid var(--accent);padding:10px 22px 10px 0;margin-top:34px;font-family:'Estedad',sans-serif;font-weight:700;font-size:42px;line-height:1.45}
.check-row{display:flex;align-items:flex-start;gap:24px;padding:24px 0;border-bottom:2px solid var(--rule)}
.check-row:last-child{border-bottom:0}
.check-box{flex:none;width:46px;height:46px;border:3.5px dashed var(--muted);margin-top:8px}
.check-text{font-family:'Estedad',sans-serif;font-weight:700;font-size:46px;line-height:1.35}
.num-badge{display:inline-flex;align-items:center;justify-content:center;width:66px;height:66px;background:var(--accent);color:var(--bg);font-family:'Estedad',sans-serif;font-weight:900;font-size:36px;line-height:1;transform:rotate(-2deg);flex:none}
.ledger{border:2.5px solid var(--fg);background:var(--card);box-shadow:10px 12px 0 var(--shadow);margin-top:auto}
.ledger .row{display:grid;grid-template-columns:120px 1fr 170px;gap:16px;align-items:center;padding:20px 24px;border-bottom:2px solid var(--rule);font-size:27px;line-height:1.5}
.ledger .row:last-child{border-bottom:0}
.ledger .row.hot{background:rgba(226,88,43,.11)}
.ledger .time{font-family:'Manrope',sans-serif;font-weight:700;direction:ltr;color:var(--muted)}
.ledger .who{font-family:'Estedad',sans-serif;font-weight:700}
`;

const icon = (name) => {
  const open = `<svg viewBox="0 0 360 360" fill="none" xmlns="http://www.w3.org/2000/svg" stroke-linecap="round" stroke-linejoin="round">`;
  const common = `stroke="currentColor" stroke-width="4"`;
  const accent = `stroke="var(--accent)" stroke-width="5"`;
  const art = {
    folder: `
      <g transform="rotate(-3 180 180)">
        <rect x="78" y="80" width="196" height="230" rx="0" ${common} fill="var(--card)"/>
        <path d="M222 80 L274 132 H222 Z" ${common} fill="var(--bg)"/>
        <path d="M108 170 H232 M108 208 H220 M108 246 H188" ${common}/>
        <circle cx="268" cy="284" r="44" ${accent} fill="none" transform="rotate(8 268 284)"/>
        <path d="M248 284 L262 298 L290 270" ${accent}/>
        <path d="M64 112 V330 H250" stroke="var(--muted)" stroke-width="3" stroke-dasharray="8 10"/>
      </g>`,
    file: `
      <rect x="104" y="76" width="184" height="238" ${common} fill="var(--card)" transform="rotate(3 196 195)"/>
      <path d="M104 76 L166 76 L206 116 L206 314 L104 314 Z" ${common} fill="var(--card)"/>
      <path d="M166 76 V116 H206" ${common}/>
      <path d="M132 170 H178 M132 202 H178 M132 234 H160" ${common}/>
      <rect x="214" y="150" width="88" height="108" ${accent} fill="var(--bg)" transform="rotate(-7 258 204)"/>
      <text x="258" y="218" text-anchor="middle" font-family="Manrope" font-weight="800" font-size="42" fill="var(--accent)" transform="rotate(-7 258 204)">v2</text>
      <path d="M258 258 V300" ${accent}/><path d="M246 288 L258 302 L270 288" ${accent}/>`,
    task: `
      <rect x="70" y="80" width="220" height="56" ${common} fill="var(--card)"/>
      <rect x="90" y="162" width="200" height="56" ${accent} fill="var(--bg)"/>
      <rect x="70" y="244" width="220" height="56" ${common} fill="var(--card)"/>
      <path d="M92 108 H120 M104 180 H132 M92 272 H120" stroke="var(--muted)" stroke-width="4"/>
      <path d="M302 190 V252" ${accent}/>
      <circle cx="302" cy="180" r="12" ${accent} fill="var(--bg)"/>
      <path d="M302 252 C302 280 284 286 284 312" ${accent}/>
      <circle cx="284" cy="324" r="16" ${accent}/>`,
    quality: `
      <rect x="82" y="66" width="196" height="244" ${common} fill="var(--card)"/>
      <rect x="132" y="50" width="96" height="34" ${common} fill="var(--bg)"/>
      <path d="M112 138 H190 M112 178 H190 M112 218 H168" ${common}/>
      <path d="M112 270 L142 286 L196 246" ${accent}/>
      <path d="M270 198 L326 300 H214 Z" ${accent} fill="var(--bg)"/>
      <path d="M270 236 V266" ${accent}/><circle cx="270" cy="282" r="2.5" fill="var(--accent)"/>
      <path d="M56 118 V340 H232" stroke="var(--muted)" stroke-width="3" stroke-dasharray="8 10"/>`,
    delivery: `
      <path d="M92 132 L180 92 L268 132 V250 L180 292 L92 250 Z" ${common} fill="var(--card)"/>
      <path d="M92 132 L180 174 L268 132 M180 174 V292" ${common}/>
      <path d="M128 112 L216 154" ${accent}/>
      <path d="M274 78 C310 78 332 108 322 146" ${accent} stroke-dasharray="6 10"/>
      <path d="M310 132 L322 148 L334 128" ${accent}/>
      <circle cx="72" cy="238" r="10" ${accent}/>
      <path d="M72 248 C72 276 48 282 48 310" ${accent}/>
      <circle cx="48" cy="322" r="16" ${accent}/>`,
    finance: `
      <path d="M112 54 H244 V306 L226 288 L208 306 L190 288 L172 306 L154 288 L136 306 L112 288 Z" ${common} fill="var(--card)"/>
      <path d="M140 112 H216 M140 148 H216 M140 184 H194 M140 236 H176" ${common}/>
      <circle cx="268" cy="270" r="42" ${accent} transform="rotate(-6 268 270)"/>
      <path d="M250 270 H286" ${accent}/>
      <path d="M70 94 V320 H238" stroke="var(--muted)" stroke-width="3" stroke-dasharray="8 10"/>`,
    version: `
      <rect x="88" y="82" width="190" height="234" ${common} fill="var(--card)" transform="rotate(-3 183 199)"/>
      <rect x="118" y="64" width="190" height="234" ${common} fill="var(--card)" transform="rotate(3 213 181)"/>
      <path d="M150 130 H254 M150 166 H254 M150 202 H222" ${common}/>
      <circle cx="264" cy="264" r="46" ${accent} transform="rotate(-8 264 264)"/>
      <path d="M244 264 L258 278 L288 248" ${accent}/>`,
    shade: `
      <rect x="76" y="86" width="208" height="104" ${common} fill="var(--card)"/>
      <rect x="98" y="112" width="56" height="56" fill="var(--accent)" stroke="currentColor" stroke-width="4"/>
      <rect x="166" y="112" width="56" height="56" fill="var(--teal-swatch,#0E4F52)" stroke="currentColor" stroke-width="4"/>
      <rect x="234" y="112" width="32" height="56" fill="var(--muted)" stroke="currentColor" stroke-width="4"/>
      <rect x="142" y="214" width="170" height="94" ${common} fill="var(--card)" transform="rotate(4 227 261)"/>
      <path d="M168 248 H268 M168 278 H242" ${common}/>
      <path d="M68 248 H132" ${accent} stroke-dasharray="6 8"/>
      <path d="M118 236 L134 250 L118 264" ${accent}/>`,
    fileAlert: `
      <path d="M108 66 L172 66 L222 116 V300 H108 Z" ${common} fill="var(--card)"/>
      <path d="M172 66 V116 H222" ${common}/>
      <path d="M136 164 H192 M136 196 H192" ${common}/>
      <path d="M240 186 L306 304 H174 Z" ${accent} fill="var(--bg)"/>
      <path d="M240 230 V262" ${accent}/><circle cx="240" cy="280" r="2.5" fill="var(--accent)"/>
      <path d="M62 102 V326 H200" stroke="var(--muted)" stroke-width="3" stroke-dasharray="8 10"/>`,
    clock: `
      <circle cx="176" cy="178" r="112" ${common} fill="var(--card)"/>
      <circle cx="176" cy="178" r="94" ${common} stroke-dasharray="2 14"/>
      <path d="M176 178 L176 110 M176 178 L228 206" ${accent}/>
      <circle cx="176" cy="178" r="8" fill="var(--accent)"/>
      <rect x="108" y="286" width="136" height="34" ${accent} fill="var(--bg)"/>
      <path d="M292 102 C320 130 326 176 308 218" ${accent} stroke-dasharray="6 10"/>
      <path d="M310 202 L306 220 L290 208" ${accent}/>`,
  };
  return `${open}${art[name] || ''}</svg>`;
};

function frame({ theme = 'paper', issue, page, total, body }) {
  return `<div class="slide ${theme}">
    <div class="rail-top">
      <div class="brand"><img src="${ICON}" alt=""><span>MORVARIZ</span></div>
      <div class="series">دفترچهٔ لابراتوار <span class="sep">/</span> ${issue}</div>
    </div>
    <div class="content">${body}</div>
    <div class="rail-bottom"><span class="page">${faDigits(page)} <span class="sep">/</span> ${faDigits(total)}</span><span class="foot">FIELD NOTES · دادهٔ نمایشی</span></div>
  </div>`;
}

const dotProgress = (current, total = 5) => {
  let out = '<div class="dot-progress">';
  for (let i = 1; i <= total; i += 1) out += `<i class="${i === current ? 'on' : ''}"></i>`;
  return `${out}</div>`;
};

/* ------------------------------------------------------------------ */
/* 01 — پرونده‌ای که گم می‌شود، تقصیر یک نفر نیست                       */
/* ------------------------------------------------------------------ */

const handoffSvg = `
<svg viewBox="0 0 960 330" width="960" height="330" fill="none" xmlns="http://www.w3.org/2000/svg" style="overflow:visible">
  <path d="M94 174 H436" stroke="currentColor" stroke-width="3" stroke-dasharray="1 13" stroke-linecap="round"/>
  <path d="M560 174 H874" stroke="currentColor" stroke-width="3" stroke-dasharray="1 13" stroke-linecap="round"/>
  <path d="M474 164 L512 184 M512 164 L474 184" stroke="var(--accent)" stroke-width="5" stroke-linecap="round"/>
  <text x="493" y="80" text-anchor="middle" font-family="Estedad" font-weight="700" font-size="25" fill="var(--accent)">تصمیم ثبت‌نشده</text>
  <path d="M493 96 V132" stroke="var(--accent)" stroke-width="3" stroke-dasharray="4 7"/>
  <g stroke="currentColor" stroke-width="4" fill="var(--card)">
    <circle cx="94" cy="174" r="19"/><circle cx="266" cy="174" r="19"/><circle cx="436" cy="174" r="19"/>
    <circle cx="640" cy="174" r="19"/><circle cx="820" cy="174" r="19"/>
  </g>
  <circle cx="436" cy="174" r="8" fill="var(--accent)" stroke="none"/>
  <circle cx="640" cy="174" r="8" fill="var(--muted)" stroke="none"/>
  <g font-family="Estedad" font-weight="700" font-size="29" fill="currentColor" text-anchor="middle" direction="rtl">
    <text x="94" y="116">کلینیک</text>
    <text x="266" y="252">واتساپ</text>
    <text x="436" y="116">میز کار</text>
    <text x="640" y="252">تولید</text>
    <text x="820" y="116">تحویل</text>
  </g>
  <g font-family="Manrope" font-weight="700" font-size="22" fill="var(--muted)" text-anchor="middle">
    <text x="266" y="286">v2</text>
    <text x="640" y="116">v1</text>
  </g>
</svg>`;

const post1 = [
  frame({
    theme: 'paper',
    issue: '۰۱',
    page: 1,
    total: 8,
    body: `
      <div class="kicker">پرونده‌ای که بین دو تیم گم می‌شود</div>
      <div class="d1" style="font-size:102px">پرونده‌ای که گم می‌شود،<br><span class="accent">تقصیر یک نفر نیست.</span></div>
      <p class="lede" style="margin-top:28px;max-width:860px;color:var(--muted)">بین کلینیک و لابراتوار دست‌به‌دست می‌شود؛ آخر کار هیچ‌کس نمی‌داند کدام نسخه معتبر است.</p>
      <div class="stamp" style="align-self:flex-start;margin-top:22px;transform:rotate(-2deg)">شمارهٔ ۰۱ · دادهٔ نمایشی</div>
      <div style="margin-top:auto;padding-top:14px">${handoffSvg}</div>`,
  }),
  frame({
    theme: 'paper',
    issue: '۰۱',
    page: 2,
    total: 8,
    body: `
      <div class="kicker">سه‌شنبه عصر / کلینیک</div>
      <div style="display:flex;flex-direction:column;gap:22px;margin-top:6px">
        <div class="slip" style="margin-left:130px;transform:rotate(-1.1deg);padding:24px 30px">
          <div class="tag solid">دکتر</div>
          <div class="d4" style="margin-top:8px">«نسخهٔ جدید را ساختید؟»</div>
        </div>
        <div class="slip" style="margin-right:130px;transform:rotate(1.2deg);background:var(--panel);padding:24px 30px">
          <div class="tag solid">تکنسین</div>
          <div class="d4" style="margin-top:8px">«ما نسخهٔ دوشنبه را داشتیم.»</div>
        </div>
      </div>
      <p class="body" style="margin-top:26px;max-width:940px">هیچ‌کس دروغ نمی‌گوید. نسخهٔ جدید در واتساپ است، نسخهٔ قبلی روی برگهٔ کنار میز، و صف تولید هنوز روی نسخهٔ اول.</p>
      <div style="margin-top:auto;display:flex;justify-content:space-between;align-items:flex-end;padding-bottom:14px">
        <div class="slip" style="width:280px;transform:rotate(-3deg);padding:18px 22px">
          <div class="tape" style="top:-16px;right:70px;transform:rotate(3deg)"></div>
          <div class="mono" style="font-size:20px;color:var(--accent)">V2</div>
          <div class="d4" style="font-size:42px;margin-top:4px">واتساپ</div>
          <div class="tiny">آخرین تغییر اینجاست</div>
        </div>
        <div class="slip" style="width:280px;transform:rotate(1.5deg);padding:18px 22px;background:var(--panel)">
          <div class="tape dark" style="top:-16px;right:62px;transform:rotate(-2deg)"></div>
          <div class="mono" style="font-size:20px;color:var(--muted)">V1</div>
          <div class="d4" style="font-size:42px;margin-top:4px">برگهٔ میز</div>
          <div class="tiny">نسخهٔ قبلی، هنوز روی میز</div>
        </div>
        <div class="slip" style="width:280px;transform:rotate(4deg);padding:18px 22px">
          <div class="tape" style="top:-16px;right:64px;transform:rotate(1deg)"></div>
          <div class="mono" style="font-size:20px;color:var(--muted)">V1</div>
          <div class="d4" style="font-size:42px;margin-top:4px">صف تولید</div>
          <div class="tiny">هنوز روی نسخهٔ اول مانده</div>
        </div>
      </div>`,
  }),
  frame({
    theme: 'teal',
    issue: '۰۱',
    page: 3,
    total: 8,
    body: `
      <div class="kicker">تشخیص</div>
      <div class="d2">مشکل از حافظهٔ آدم‌ها نیست.</div>
      <p class="lede" style="margin-top:28px;max-width:900px;color:var(--muted)">جایی است که کار از یک دست به دست دیگر می‌رود و از تصمیم قبلی ردی نمی‌ماند.</p>
      <div style="margin-top:auto;padding-bottom:8px">
        <div class="list-row"><span class="qmark">؟</span><span class="d4" style="font-size:50px">کدام نسخه معتبر است؟</span></div>
        <div class="list-row"><span class="qmark">؟</span><span class="d4" style="font-size:50px">تغییر را چه کسی تأیید کرد؟</span></div>
        <div class="list-row"><span class="qmark">؟</span><span class="d4" style="font-size:50px">کدام مسئول باید خبردار می‌شد؟</span></div>
      </div>`,
  }),
  frame({
    theme: 'paper',
    issue: '۰۱',
    page: 4,
    total: 8,
    body: `
      <div class="kicker">یک تغییر کوچک</div>
      <div class="d3">«رنگش را <span class="latin accent">A2</span> کن.»</div>
      <p class="body" style="margin-top:24px;max-width:900px">یک پیام تلفنی، یک تغییر واقعی. تغییر دوم فقط شفاهی ثبت شد؛ نه روی نسخه‌ای که در تولید است، نه جایی که تکنسین بعدی می‌بیند.</p>
      <div style="position:relative;flex:1;margin-top:20px;min-height:360px">
        <div class="slip" style="position:absolute;right:36px;top:48px;width:520px;transform:rotate(-2.2deg);padding:26px 30px">
          <div class="tape" style="top:-16px;right:190px;transform:rotate(-1deg)"></div>
          <div class="tag" style="border-color:var(--fg)">نسخهٔ ۰۱</div>
          <div style="display:grid;grid-template-columns:1fr 1fr;gap:20px 24px;margin-top:18px;font-size:29px;line-height:1.5">
            <div><span class="tiny">رنگ</span><br><b style="font-family:Estedad">A1</b></div>
            <div><span class="tiny">فرم لبه</span><br><b style="font-family:Estedad">گرد</b></div>
            <div><span class="tiny">واحد</span><br><b style="font-family:Estedad">سه‌واحدی</b></div>
            <div><span class="tiny">وضعیت</span><br><b style="font-family:Estedad">در تولید</b></div>
          </div>
        </div>
        <div class="slip" style="position:absolute;left:28px;top:148px;width:500px;transform:rotate(2.4deg);background:var(--panel);padding:26px 30px">
          <div class="tape dark" style="top:-16px;right:180px;transform:rotate(2deg)"></div>
          <div class="tag" style="border-color:var(--accent);color:var(--accent)">نسخهٔ ۰۲ · تلفنی</div>
          <div style="display:grid;grid-template-columns:1fr 1fr;gap:18px 24px;margin-top:18px;font-size:29px;line-height:1.5">
            <div><span class="tiny">رنگ</span><br><b style="font-family:Estedad;color:var(--accent);font-size:38px">A2</b></div>
            <div><span class="tiny">تأییدکننده</span><br><b style="font-family:Estedad">تماس تلفنی</b></div>
          </div>
          <div style="margin-top:16px;border-top:2px dashed var(--rule);padding-top:12px" class="tiny">جایی ثبت نشده که مسئول تولید ببیند</div>
        </div>
        <div style="position:absolute;left:430px;bottom:-6px;font-family:Estedad;font-weight:900;font-size:96px;color:var(--accent);transform:rotate(-6deg)">؟</div>
      </div>`,
  }),
  frame({
    theme: 'ink',
    issue: '۰۱',
    page: 5,
    total: 8,
    body: `
      <div class="kicker">هزینهٔ واقعی</div>
      <div class="d1" style="font-size:176px;line-height:1;color:var(--accent);margin-top:6px">دوباره‌کاری</div>
      <svg viewBox="0 0 900 100" width="900" height="100" fill="none" style="margin-top:8px">
        <g stroke="currentColor" stroke-width="7">
          <path d="M40 50 H232 M262 50 H454"/>
          <path d="M560 50 H752 M782 50 H860"/>
        </g>
        <path d="M492 24 L528 50 L492 76 M528 24 L492 50 L528 76" stroke="var(--accent)" stroke-width="7" stroke-linecap="round"/>
        <circle cx="247" cy="50" r="15" fill="var(--bg)" stroke="currentColor" stroke-width="5"/>
        <circle cx="545" cy="50" r="15" fill="var(--bg)" stroke="currentColor" stroke-width="5"/>
      </svg>
      <p class="lede" style="margin-top:26px;max-width:900px">فقط یک پروتز جدید نیست. نوبت بیمار عقب می‌افتد، تکنسین روی کار قبلی دوباره وقت می‌گذارد و اعتماد بین دو تیم ترک می‌خورد.</p>
      <div class="tag" style="border-color:var(--accent);color:var(--accent);margin-top:auto;align-self:flex-start;font-size:28px;padding:10px 20px 8px">زمان + اعتماد</div>`,
  }),
  frame({
    theme: 'paper',
    issue: '۰۱',
    page: 6,
    total: 8,
    body: `
      <div class="kicker">قبل از شروع</div>
      <div class="d2">سه چیز را روی یک پرونده ثبت کن.</div>
      <div style="margin-top:26px;border-top:3px solid var(--fg)">
        <div class="check-row" style="align-items:center;padding:28px 0">
          <span class="num-badge">۱</span>
          <div><div class="check-text">نسخهٔ معتبر</div><div class="note" style="margin-top:2px">آخرین نسخه‌ای که تولید باید رویش بماند</div></div>
        </div>
        <div class="check-row" style="align-items:center;padding:28px 0">
          <span class="num-badge" style="background:var(--fg);color:var(--bg)">۲</span>
          <div><div class="check-text">تأییدکنندهٔ تغییر</div><div class="note" style="margin-top:2px">اسم کسی که تغییر را قبول کرده</div></div>
        </div>
        <div class="check-row" style="align-items:center;padding:28px 0">
          <span class="num-badge" style="background:var(--fg);color:var(--bg)">۳</span>
          <div><div class="check-text">وضعیت فعلی کار</div><div class="note" style="margin-top:2px">دست کیست و قدم بعدی چیست</div></div>
        </div>
      </div>
      <div class="slip" style="margin-top:auto;padding:20px 26px;background:var(--panel);box-shadow:none;transform:rotate(-.8deg)">
        <span class="body" style="font-weight:500">اگر جواب هر کدام در دو جای مختلف است، کار هنوز آمادهٔ شروع نیست.</span>
      </div>`,
  }),
  frame({
    theme: 'paper2',
    issue: '۰۱',
    page: 7,
    total: 8,
    body: `
      <div class="kicker">در Morvariz</div>
      <div class="d2" style="font-size:88px">تغییر روی همان پرونده می‌ماند.</div>
      <p class="body" style="margin-top:24px;max-width:920px">هر تغییر ثبت می‌شود: چه کسی، چه زمانی، چه چیزی را عوض کرد. نسخهٔ قبلی هم پاک نمی‌شود؛ کنار نسخهٔ تازه می‌ماند تا بشود برگشت و دید.</p>
      <div class="ledger">
        <div class="row"><span class="time">16:05</span><span class="who">کلینیک / نسخهٔ ۱ ثبت شد</span><span class="tag" style="justify-self:start">پذیرش</span></div>
        <div class="row hot"><span class="time">16:42</span><span class="who">دکتر / تغییر رنگ به A2</span><span class="tag" style="justify-self:start;border-color:var(--accent);color:var(--accent)">تغییر</span></div>
        <div class="row"><span class="time">16:45</span><span class="who">تکنسین / نسخهٔ ۲ ثبت شد</span><span class="tag" style="justify-self:start">تولید</span></div>
      </div>
      <div class="tiny" style="margin-top:16px">نمونهٔ نمایشی از ثبت تغییر روی یک پرونده</div>`,
  }),
  frame({
    theme: 'night',
    issue: '۰۱',
    page: 8,
    total: 8,
    body: `
      <div class="kicker">دفترچهٔ لابراتوار · پایان</div>
      <div class="d2" style="font-size:86px;line-height:1.28">پرونده وقتی گم می‌شود که تصمیم‌ها جایی ثبت نشوند که کار انجام می‌شود.</div>
      <div style="height:3px;background:var(--accent);width:180px;margin:46px 0 34px"></div>
      <div style="border-right:6px solid var(--accent);padding-right:26px">
        <div class="d4" style="font-size:46px;line-height:1.5">این را برای کسی بفرست که هنوز نسخه‌ها را در واتساپ نگه می‌دارد.</div>
        <div class="note" style="margin-top:14px;color:var(--muted)">ذخیره‌اش کن؛ دفعهٔ بعد که نسخه‌ها قاطی شدند، همین را نشان بده.</div>
      </div>
      <div style="margin-top:auto;display:flex;justify-content:space-between;align-items:center">
        <span class="tag" style="border-color:var(--accent);color:var(--accent)">MORVARIZ</span>
        <span class="tiny">دفترچهٔ لابراتوار · شمارهٔ ۰۱</span>
      </div>`,
  }),
];

/* ------------------------------------------------------------------ */
/* 02 — قبل از فرستادن قالب، این ۵ سؤال را بپرس                        */
/* ------------------------------------------------------------------ */

const questions = [
  {
    q: 'اگر نسخه‌ام فردا عوض شد، کدام نسخه معتبر است؟',
    body: 'جواب خوب مشخص است: یک نسخه روی پرونده می‌ماند و بقیه کنار گذاشته می‌شوند. اگر جواب «توی واتساپ می‌فرستیم» بود، یعنی هنوز یک نسخهٔ رسمی وجود ندارد.',
  },
  {
    q: 'کار من الان دقیقاً کجاست؟',
    body: 'منظور فقط «در حال ساخت» نیست. باید بفهمی دست چه کسی است، آخرین تغییر چه بود و قدم بعدی چیست؛ وگرنه هر پیگیری یک تماس تلفنی می‌شود.',
  },
  {
    q: 'اگر قالب یا اسکن مشکل داشت، قبل از شروع تولید به من می‌گویید؟',
    body: 'بهتر است سؤال و جوابش قبل از برش یا چاپ ثبت شود. اگر لابراتوار اول کار را شروع می‌کند و بعد می‌پرسد، دوباره‌کاری از همان‌جا شروع شده است.',
  },
  {
    q: 'اگر تغییر از سمت من بیاید، هزینه و مسئولیت دوباره‌کاری چطور حساب می‌شود؟',
    body: 'این را قبل از شروع کار روشن کن، نه وسط دعوا. جواب خوب می‌گوید چه چیزی دوباره‌کاری حساب می‌شود و کدام تغییر روی هزینه می‌آید.',
  },
  {
    q: 'تحویل چطور ثبت می‌شود؟',
    body: 'روش ارسال، کد رهگیری و مسئول تحویل باید روی همان پرونده بمانند. «فرستادیم» کافی نیست؛ باید معلوم باشد کدام سفارش کجاست.',
  },
];

function questionSlide(item, idx) {
  const flip = idx % 2 === 0; // Q2, Q4: numeral on the other side
  const theme = idx % 2 === 0 ? 'paper2' : 'paper';
  const side = flip ? 'left' : 'right';
  const pad = flip ? 'padding-left:210px' : 'padding-right:210px';
  return frame({
    theme,
    issue: '۰۲',
    page: idx + 2,
    total: 7,
    body: `
      <div style="position:relative;flex:1;display:flex;flex-direction:column;${pad}">
        <div class="bignum-outline" style="position:absolute;${side}:0;top:-26px;font-size:236px">${faDigits(idx + 1)}</div>
        <div class="kicker" style="margin-bottom:18px">از لابراتوار بپرس</div>
        <div class="d3" style="font-size:74px">${item.q}</div>
        <p class="body" style="margin-top:34px">${item.body}</p>
        <div style="margin-top:auto;display:flex;align-items:center;justify-content:space-between">
          ${dotProgress(idx + 1, 5)}
          <span class="tiny">سؤال ${faDigits(idx + 1)} از ۵</span>
        </div>
      </div>`,
  });
}

const post2 = [
  frame({
    theme: 'teal',
    issue: '۰۲',
    page: 1,
    total: 7,
    body: `
      <div class="kicker">قبل از فرستادن قالب</div>
      <div class="d1" style="font-size:108px">قبل از فرستادن قالب،<br>این <span class="accent">۵</span> سؤال را بپرس.</div>
      <p class="lede" style="margin-top:28px;max-width:880px;color:var(--muted)">جواب‌ها می‌گویند کار چطور پیش می‌رود؛ نه فقط قیمت و زمان تحویل.</p>
      <div style="margin-top:auto;display:flex;align-items:flex-end;justify-content:space-between;gap:30px;padding-bottom:6px">
        <div style="font-family:Estedad;font-weight:900;font-size:330px;line-height:.78;color:var(--accent);margin-right:-10px">۵</div>
        <div class="slip" style="width:520px;transform:rotate(1.6deg);background:#F2EDE3;color:#141413;border-color:#141413;box-shadow:10px 12px 0 rgba(0,0,0,.26);padding:26px 30px 22px">
          <div class="tape" style="top:-16px;right:200px;transform:rotate(-2deg)"></div>
          <div class="tag" style="border-color:#141413;color:#141413">چک‌لیست سفارش</div>
          <div style="margin-top:16px">
            ${[1, 2, 3, 4, 5].map((n) => `<div style="display:flex;align-items:center;gap:16px;padding:8px 0;border-bottom:2px solid rgba(20,20,19,.15)"><span style="width:30px;height:30px;border:3px solid #141413;display:block;flex:none"></span><span style="flex:1;height:10px;background:${n === 3 ? 'var(--accent)' : 'rgba(20,20,19,.18)'};max-width:${n === 3 ? '65%' : '85%'}"></span></div>`).join('')}
          </div>
          <div class="tiny" style="margin-top:12px;color:#5f584e">قبل از سفارش بعدی، جواب‌ها را بگیر</div>
        </div>
      </div>`,
  }),
  ...questions.map((item, idx) => questionSlide(item, idx)),
  frame({
    theme: 'paper',
    issue: '۰۲',
    page: 7,
    total: 7,
    body: `
      <div class="kicker">قبل از سفارش بعدی</div>
      <div class="d2">این پنج سؤال را بپرس.</div>
      <p class="body" style="margin-top:26px;max-width:900px">جواب‌ها را با هم مقایسه کن. شلوغی لابراتوار مهم نیست؛ باید بدانی کارت کجاست و تصمیم‌ها کجا ثبت می‌شوند.</p>
      <div style="display:flex;flex-wrap:wrap;gap:12px;margin-top:30px">
        ${['نسخهٔ معتبر', 'وضعیت کار', 'ابهام قالب', 'دوباره‌کاری', 'ثبت تحویل'].map((t) => `<span class="tag solid" style="font-size:26px;padding:9px 18px 6px">${t}</span>`).join('')}
      </div>
      <div class="slip" style="margin-top:auto;padding:26px 30px;background:var(--panel);box-shadow:none;display:flex;align-items:center;gap:24px;transform:rotate(.6deg)">
        <span class="bignum-outline" style="font-size:104px;-webkit-text-stroke:3px var(--fg);flex:none">+</span>
        <div>
          <div class="d4" style="font-size:46px">سؤال ششم تو چیست؟</div>
          <div class="note" style="margin-top:4px">ذخیره‌اش کن تا قبل از سفارش بعدی دم دستت باشد.</div>
        </div>
      </div>`,
  }),
];

/* ------------------------------------------------------------------ */
/* 03 — شش ایستگاه                                                     */
/* ------------------------------------------------------------------ */

const stations = [
  {
    name: 'پذیرش',
    title: 'نسخهٔ معتبر',
    body: 'چه چیزی سفارش داده شده، چه کسی تأیید کرده و آخرین نسخه کدام است؟ این سه جواب باید روی یک پرونده باشند.',
    ask: 'آخرین نسخه کدام است و چه کسی تأییدش کرد؟',
    art: 'folder',
  },
  {
    name: 'طراحی و فایل',
    title: 'فایل و نسخه‌اش',
    body: 'فایل طراحی، شمارهٔ نسخه و تأیید نهایی کنار هم ثبت می‌شوند. فایل جدید جای قبلی را بی‌سروصدا نمی‌گیرد.',
    ask: 'کدام نسخه از فایل نهایی است؟',
    art: 'file',
  },
  {
    name: 'تولید',
    title: 'کار دست کیست؟',
    body: 'هر مرحله یک مسئول و یک وضعیت دارد: در انتظار شروع، در جریان، متوقف. پس معلوم است کار کجا مانده و قدم بعدی با کیست.',
    ask: 'الان دست کیست و قدم بعدی چیست؟',
    art: 'task',
  },
  {
    name: 'کنترل کیفیت',
    title: 'تصمیم ترخیص',
    body: 'بازرسی‌ها، مغایرت‌ها و هشدارها قبل از تحویل روی پرونده ثبت می‌شوند. هشدار باقی‌مانده پنهان نمی‌شود؛ روی تصمیم می‌ماند.',
    ask: 'چه بررسی‌هایی انجام شد و هشداری مانده؟',
    art: 'quality',
  },
  {
    name: 'تحویل',
    title: 'خروج از لابراتوار',
    body: 'روش ارسال، کد رهگیری، مسئول تحویل و تأیید دریافت روی همان پرونده ثبت می‌شوند. پرونده تا تحویل نشود بسته نمی‌شود.',
    ask: 'با چه روشی، چه کدی و تحویل به چه کسی؟',
    art: 'delivery',
  },
  {
    name: 'مالی',
    title: 'صورت‌حساب',
    body: 'هزینهٔ واقعی، پرداخت و مانده روی همان پرونده می‌ماند تا مالی از تولید جدا نشود.',
    ask: 'هزینه و مانده روی کدام صورت‌حساب است؟',
    art: 'finance',
  },
];

function stationSlide(s, idx) {
  const themes = ['paper', 'paper2', 'paper', 'teal', 'paper', 'paper2'];
  const flip = idx % 2 === 1; // 2, 4, 6 have art on the other side
  const content = `
    <div>
      <div class="kicker" style="margin-bottom:14px">ایستگاه ${faDigits(idx + 1)} از ۶ · ${s.name}</div>
      <div class="d2" style="font-size:86px">${s.title}</div>
      <p class="body" style="margin-top:28px">${s.body}</p>
      <div class="ask">${s.ask}</div>
    </div>
    <div class="art">${icon(s.art)}</div>`;
  return frame({
    theme: themes[idx],
    issue: '۰۳',
    page: idx + 2,
    total: 8,
    body: `<div class="station ${flip ? 'flip' : ''}">${flip ? content.replace(/(<div>\s*<div class="kicker"[\s\S]*?<\/div>\s*<\/div>)(\s*<div class="art">[\s\S]*?<\/div>)/, '$2$1') : content}</div>`,
  });
}

const post3 = [
  frame({
    theme: 'paper',
    issue: '۰۳',
    page: 1,
    total: 8,
    body: `
      <div class="kicker">مسیر پرونده</div>
      <div class="d1" style="font-size:154px">شش ایستگاه</div>
      <p class="lede" style="margin-top:22px;max-width:900px">هر پرونده باید از این شش ایستگاه رد شود. اگر یکی خالی بماند، دوباره‌کاری از همان‌جا شروع می‌شود.</p>
      <div class="cover-map">
        ${stations.map((s, i) => `<div class="stop"><span class="num">${faDigits(i + 1)}</span><div><div class="name">${s.name}</div><div class="sub">${['نسخهٔ معتبر', 'فایل نهایی', 'مسئول کار', 'تصمیم ترخیص', 'کد رهگیری', 'صورت‌حساب'][i]}</div></div></div>`).join('')}
      </div>`,
  }),
  ...stations.map((s, idx) => stationSlide(s, idx)),
  frame({
    theme: 'night',
    issue: '۰۳',
    page: 8,
    total: 8,
    body: `
      <div class="kicker">دفترچهٔ لابراتوار · پایان</div>
      <div class="d2" style="font-size:90px">پروندهٔ خوب را می‌شود برگشت و دید.</div>
      <p class="lede" style="margin-top:30px;max-width:920px;color:var(--muted)">این شش ایستگاه را روی یک برگه بکش و کنار میزت بچسبان. بعد ببین در کار روزمره کدام‌شان بیشتر خالی می‌ماند؛ همان‌جا نقطهٔ شروع اصلاح است.</p>
      <div style="margin-top:auto;display:flex;align-items:center;justify-content:space-between">
        <div style="display:flex;gap:12px">
          ${stations.map((s, i) => `<div style="width:72px;height:72px;border:2.5px solid var(--rule);display:flex;align-items:center;justify-content:center;font-family:Estedad;font-weight:900;font-size:30px;color:${i === 3 ? 'var(--accent)' : 'var(--fg)'}">${faDigits(i + 1)}</div>`).join('')}
        </div>
        <span class="tag" style="border-color:var(--accent);color:var(--accent)">MORVARIZ</span>
      </div>`,
  }),
];

/* ------------------------------------------------------------------ */
/* 04 — فوری یعنی واضح، نه ناقص                                       */
/* ------------------------------------------------------------------ */

const urgentItems = [
  {
    label: 'نسخه',
    title: 'نسخهٔ نهایی را ببند.',
    body: 'قبل از شروع، آخرین نسخه و تأییدکننده‌اش معلوم باشد. دو نسخهٔ فعال یعنی هیچ‌کس نمی‌داند کدام درست است.',
    art: 'version',
    ask: 'آخرین نسخه کدام است و چه کسی تأییدش کرد؟',
  },
  {
    label: 'رنگ و فرم',
    title: 'جزئیات را قابل استناد کن.',
    body: 'کد رنگ، عکس مرجع و توضیح تغییر را روی همان پرونده بگذار. «همان رنگ قبلی» برای کسی که پروندهٔ قبلی را ندیده، معنی ندارد.',
    art: 'shade',
    ask: 'کد رنگ و عکس مرجع کجاست؟',
  },
  {
    label: 'فایل',
    title: 'ابهام را قبل از ساخت بپرس.',
    body: 'اگر اسکن یا فایل جای سؤال دارد، قبل از شروع تولید بپرس. جلو زدن از یک ابهام آن را برنمی‌دارد؛ فقط دیرتر معلومش می‌کند.',
    art: 'fileAlert',
    ask: 'این فایل آمادهٔ تولید است یا جای سؤال دارد؟',
  },
  {
    label: 'تحویل',
    title: 'تحویل را از قبل مشخص کن.',
    body: 'مسئول تحویل، روش ارسال و زمان واقعی را بنویس. «هر چه زودتر» زمان تحویل نیست.',
    art: 'clock',
    ask: 'چه کسی، با چه روشی و چه زمانی تحویل می‌گیرد؟',
  },
];

function urgentItemSlide(item, idx) {
  const theme = idx % 2 === 0 ? 'paper' : 'paper2';
  const flip = idx % 2 === 1;
  const content = `
    <div>
      <div class="kicker" style="margin-bottom:12px">فوری، بدون حدس · ${item.label}</div>
      <div class="d2" style="font-size:82px">${item.title}</div>
      <p class="body" style="margin-top:28px">${item.body}</p>
      <div class="ask">${item.ask}</div>
    </div>
    <div class="art">${icon(item.art)}</div>`;
  return frame({
    theme,
    issue: '۰۴',
    page: idx + 3,
    total: 7,
    body: `<div class="station ${flip ? 'flip' : ''}">${flip ? content.replace(/(<div>\s*<div class="kicker"[\s\S]*?<\/div>\s*<\/div>)(\s*<div class="art">[\s\S]*?<\/div>)/, '$2$1') : content}</div>`,
  });
}

const post4 = [
  frame({
    theme: 'paper',
    issue: '۰۴',
    page: 1,
    total: 7,
    body: `
      <div class="kicker">سفارش فوری</div>
      <div class="d1" style="font-size:130px;line-height:1.24">فوری یعنی <span class="accent" style="text-decoration:underline;text-decoration-color:var(--accent);text-decoration-thickness:12px;text-underline-offset:14px">واضح،</span><br>نه ناقص.</div>
      <p class="lede" style="margin-top:38px;max-width:860px">سفارش امروز بیشتر از همیشه به اطلاعات کامل نیاز دارد؛ وگرنه سرعت فقط دوباره‌کاری را جلو می‌اندازد.</p>
      <div style="margin-top:auto;display:flex;align-items:flex-end;justify-content:space-between;gap:30px">
        <div class="stamp" style="font-size:38px;padding:16px 28px 12px;transform:rotate(-2.4deg)">فوری ≠ ناقص</div>
        <svg viewBox="0 0 420 310" width="420" height="310" fill="none" style="margin-bottom:-8px">
          <rect x="120" y="10" width="170" height="52" fill="var(--accent)" transform="rotate(-3 205 36)"/>
          <text x="205" y="49" text-anchor="middle" font-family="Estedad" font-weight="900" font-size="34" fill="var(--bg)" transform="rotate(-3 205 36)">امروز</text>
          <circle cx="210" cy="192" r="94" stroke="currentColor" stroke-width="5" fill="var(--bg)"/>
          <circle cx="210" cy="192" r="76" stroke="currentColor" stroke-width="3" stroke-dasharray="2 12"/>
          <path d="M210 192 V130 M210 192 L266 222" stroke="var(--accent)" stroke-width="7" stroke-linecap="round"/>
          <circle cx="210" cy="192" r="9" fill="var(--accent)"/>
          <path d="M40 304 H380" stroke="currentColor" stroke-width="4"/>
        </svg>
      </div>`,
  }),
  frame({
    theme: 'teal',
    issue: '۰۴',
    page: 2,
    total: 7,
    body: `
      <div class="kicker">قبل از شروع</div>
      <div class="d2" style="font-size:84px">سفارش فوری معمولاً کجا گیر می‌کند؟</div>
      <div style="margin-top:auto;border-top:3px solid var(--rule)">
        ${['نسخهٔ بدون تأیید نهایی', 'رنگ و فرم با «همان قبلی»', 'فایل یا اسکن ناقص', 'تحویل بدون مسئول مشخص'].map((t) => `<div class="check-row"><span class="check-box" style="border-color:var(--muted)"></span><span class="check-text">${t}</span></div>`).join('')}
      </div>
      <div class="note" style="margin-top:22px;color:var(--muted)">هر مورد خالی، یک توقف کوچک در خط تولید است.</div>`,
  }),
  ...urgentItems.map((item, idx) => urgentItemSlide(item, idx)),
  frame({
    theme: 'night',
    issue: '۰۴',
    page: 7,
    total: 7,
    body: `
      <div class="kicker">یادداشت آخر</div>
      <div class="d2">فوریت با عجله فرق دارد.</div>
      <p class="lede" style="margin-top:28px;max-width:900px">کار فوری با اطلاعات کامل شروع می‌شود، نه با حدس.</p>
      <div style="border:3px solid var(--accent);padding:28px 30px;margin-top:34px;background:var(--panel)">
        <div class="d4" style="font-size:44px;line-height:1.5">این چهار مورد را قبل از سفارش بعدی چک کن.</div>
        <div class="note" style="margin-top:12px;color:var(--muted)">ذخیره‌اش کن؛ وقت سفارش فوری، فرصت گشتن دنبالش نیست.</div>
      </div>
      <div style="margin-top:auto;display:flex;justify-content:space-between;align-items:center">
        <span class="tag" style="border-color:var(--accent);color:var(--accent)">MORVARIZ</span>
        <span class="tiny">دفترچهٔ لابراتوار · شمارهٔ ۰۴</span>
      </div>`,
  }),
];

const posts = [
  { id: '2026-12-29-lost-case-fa', slug: 'p01-lost-case', slides: post1 },
  { id: '2026-12-31-five-questions-fa', slug: 'p02-five-questions', slides: post2 },
  { id: '2027-01-02-six-stations-fa', slug: 'p03-six-stations', slides: post3 },
  { id: '2027-01-03-urgent-clear-fa', slug: 'p04-urgent-clear', slides: post4 },
];

(async () => {
  const only = process.argv.find((arg) => arg.startsWith('--only='));
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'morvariz-field-notes-'));
  const browser = await chromium.launch({ channel: 'chrome', headless: true, args: ['--allow-file-access-from-files'] });
  const page = await browser.newPage({ viewport: { width: 1080, height: 1350 }, deviceScaleFactor: 1 });
  try {
    for (const post of posts) {
      if (only && !only.includes(post.slug)) continue;
      const dir = path.join(OUT, post.slug);
      fs.mkdirSync(dir, { recursive: true });
      for (let i = 0; i < post.slides.length; i += 1) {
        const html = `<!doctype html><html lang="fa" dir="rtl"><head><meta charset="utf-8"><title>${post.slug}-${i + 1}</title><style>${css}</style></head><body>${post.slides[i]}</body></html>`;
        const htmlFile = path.join(tmpDir, `${post.slug}-${String(i + 1).padStart(2, '0')}.html`);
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
        await page.waitForTimeout(200);
        const outFile = path.join(dir, `slide-${String(i + 1).padStart(2, '0')}.jpg`);
        await page.screenshot({ path: outFile, type: 'jpeg', quality: 93, animations: 'disabled' });
        console.log(`${post.slug} slide-${String(i + 1).padStart(2, '0')} -> ${path.relative(ROOT, outFile)} (${Math.round(fs.statSync(outFile).size / 1024)}KB)`);
      }
    }
  } finally {
    await browser.close();
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
})().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
