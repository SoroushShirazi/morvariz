/*
 * Zine / risograph override layer for CASE ROOM.
 * Newsprint, Estedad display + Shabnam body (Lalezar only for poster/ghost), cut-paper collage, halftone, tape.
 * Appended after the base dossier CSS inside compose-case-room.cjs.
 */
module.exports.buildZineCss = function buildZineCss({ fileUrl, lalezar, shabnam }) {
  const face = (family, weight, file, format) =>
    `@font-face{font-family:'${family}';font-weight:${weight};font-style:normal;src:url('${fileUrl(file)}') format('${format}');}`;
  return `
${face('Lalezar', 400, lalezar, 'truetype')}
${face('Shabnam', 400, shabnam.regular, 'woff2')}
${face('Shabnam', 500, shabnam.medium, 'woff2')}
${face('Shabnam', 700, shabnam.bold, 'woff2')}

/* ---- reset type & surfaces ---- */
.slide, .slide *{font-family:'Shabnam','Vazirmatn',sans-serif !important}
.slide{z-index:0;padding:30px 40px 24px !important;background:var(--zbg) !important;color:var(--zfg) !important}
.slide:before{display:none !important}
.slide:after{opacity:.10 !important;mix-blend-mode:multiply !important;z-index:40 !important}
.z-paper,.z-scene,.z-cost,.z-close,.z-bench{--paper:#FBF5EA;--paper-fg:#1A1713;--paper-muted:#5C5448;--card:#FBF5EA;--panel:#EFE6D7;--shadow:rgba(26,23,19,.22)}
.z-paper{--zbg:#F3EBDD;--zfg:#1A1713;--zmuted:#6B6254;--zline:rgba(26,23,19,.24);--bg:#F3EBDD;--fg:#1A1713;--muted:#6B6254;--rule:rgba(26,23,19,.24)}
.z-scene{--zbg:var(--acc);--zfg:var(--acc-fg);--zmuted:rgba(26,23,19,.6);--zline:rgba(26,23,19,.3);--bg:var(--acc);--fg:var(--acc-fg);--muted:var(--zmuted);--rule:var(--zline)}
.z-cost,.z-close{--zbg:#171512;--zfg:#F4EDDF;--zmuted:#BDB2A2;--zline:rgba(244,237,223,.3);--bg:#171512;--fg:#F4EDDF;--muted:#BDB2A2;--rule:rgba(244,237,223,.3)}
.z-cost:after,.z-close:after{opacity:.13 !important;mix-blend-mode:screen !important}
.z-bench{--zbg:var(--acc);--zfg:var(--acc-fg);--zmuted:rgba(26,23,19,.6);--zline:rgba(26,23,19,.3);--bg:var(--acc);--fg:var(--acc-fg);--muted:var(--zmuted);--rule:var(--zline)}

/* display type = Estedad (Lalezar only for cost poster + ghosts) */
.slide .d1,.slide .d2,.slide .d3,.slide .d4,
.slide .cover-title,.slide .scene-time,.slide .ev-sheet .etitle,
.slide .cmp-head h3,.slide .cmp-verdict,.slide .cmp-mid .neq,
.slide .root-statement,.slide .root-verdict,.slide .rnode .l,.slide .rconn,
.slide .rule-statement,.slide .rule-point .pt,.slide .rule-point .num,
.slide .mv-statement,.slide .mv-kicker span,
.slide .bench-title,.slide .close-quote,.slide .close-next b,.slide .close-brand,
.slide .qmark,.slide .fact-sheet .fhead,.slide .rule-foot b
{font-family:'Estedad','Shabnam',sans-serif !important;font-weight:800 !important;letter-spacing:0 !important}
.slide .cover-title,.slide .scene-time,.slide .ev-sheet .etitle,.slide .bench-title,.slide .close-quote,.slide .rule-statement{font-weight:900 !important}
.slide .cost-word,.slide .mv-ghost,.slide .close-ghost,.slide .cover-ghost{font-family:'Lalezar',sans-serif !important;font-weight:400 !important}
.slide .mast{font-family:'Manrope',sans-serif !important;font-weight:800 !important}
.slide .mono,.slide .code,.slide .time,.slide .t{font-family:'Shabnam',sans-serif !important;letter-spacing:0 !important}

/* header + footer: zine folio, no tech rails */
.rail-top{height:36px !important;border-bottom:2px solid var(--zline);padding-bottom:6px}
.mast{gap:8px !important;font-size:26px !important;color:var(--zfg) !important;letter-spacing:.08em !important}
.mast img{width:24px !important;height:24px !important;border-radius:50% !important;filter:grayscale(1) contrast(1.2)}
.mast .sep{opacity:.55 !important;font-size:20px !important;margin:0 2px !important}
.mast .fa{display:none !important}
.case-tag{font-family:'Shabnam',sans-serif !important;font-size:19px !important;font-weight:500 !important;color:var(--zmuted) !important;letter-spacing:0 !important}
.case-tag b{color:var(--acc) !important;margin:0 5px !important}
.content{padding:26px 0 16px !important;display:flex !important;flex-direction:column}
.rail-bottom{border-top:2px solid var(--zline) !important;padding-top:8px !important;font-family:'Shabnam',sans-serif !important;font-size:17px !important;line-height:1.5 !important;letter-spacing:0 !important;color:var(--zmuted) !important}
.rail-bottom .pg{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:19px !important;color:var(--zfg) !important}
.rail-bottom .mid{font-family:'Shabnam',sans-serif !important;letter-spacing:0 !important}
.kicker{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:22px !important;color:var(--acc-text) !important;gap:10px !important;margin-bottom:14px !important}
.kicker:before{width:30px !important;height:4px !important}
.stamp{display:inline-block;border:2px solid #1A1713 !important;outline:none !important;border-radius:999px;background:var(--acc) !important;color:var(--acc-fg) !important;padding:8px 18px 6px !important;font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:20px !important;transform:rotate(3deg) !important;box-shadow:4px 4px 0 #1A1713}
.pill{border-radius:999px !important;border:2px solid var(--acc) !important;font-family:'Shabnam',sans-serif !important;font-weight:700 !important}
.halftone{display:block}
.mark{background:var(--acc) !important;color:var(--acc-fg) !important}
.rail-bottom .end{font-family:'Manrope',sans-serif !important;font-weight:700 !important;font-size:15px !important;letter-spacing:.06em !important}

/* ---------- 01 cover ---------- */
.z-cover .cover{position:relative}
.z-cover .content{overflow:hidden;padding-bottom:0 !important}
.z-close .content{padding-bottom:0 !important}
.cover .eyebrow{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:24px !important;color:var(--acc-text) !important;gap:10px !important;margin-bottom:10px !important}
.cover .eyebrow i{width:34px !important;height:4px !important}
.cover-title{font-size:124px !important;line-height:1.16 !important;color:#1A1713 !important;max-width:960px !important;position:relative;z-index:2}
.cover-hook{font-family:'Shabnam',sans-serif !important;font-size:30px !important;line-height:1.75 !important;font-weight:500 !important;color:var(--acc-fg) !important;background:var(--acc) !important;padding:14px 22px 11px !important;margin-top:18px !important;max-width:820px !important;display:inline-block;transform:rotate(-1.2deg);box-shadow:6px 6px 0 #1A1713;position:relative;z-index:2}
.cover-ghost{font-size:340px !important;line-height:.85 !important;color:var(--acc) !important;-webkit-text-stroke:0 !important;opacity:.13 !important;left:4px !important;bottom:38px !important;transform:rotate(-7deg) !important}
.cover-bottom{gap:14px !important;padding-top:8px !important;align-items:flex-end !important}
.cover-art{width:392px !important;height:392px !important;background:transparent !important;border:0 !important;padding:0 !important;transform:rotate(-2deg);filter:drop-shadow(7px 7px 0 rgba(26,23,19,.15))}
.cover-art:before,.cover-art:after{display:none !important}
.cover-art .art-index{font-family:'Shabnam',sans-serif !important;font-size:15px !important;letter-spacing:.06em !important;color:#1A1713 !important;right:4px !important;top:0 !important;background:#FBF5EA;padding:2px 8px;border:1.5px solid #1A1713}
.cover-art .art-cap{font-family:'Shabnam',sans-serif !important;font-size:19px !important;color:#453E33 !important;left:4px !important;bottom:10px !important}
.cover-facts{padding-bottom:4px !important;flex:1}
.fact-sheet{background:#FBF5EA !important;color:#1A1713 !important;border:2px solid #1A1713 !important;box-shadow:9px 9px 0 var(--acc) !important;transform:rotate(2deg) !important;padding:22px 24px 16px !important}
.fact-sheet .fhead{border-bottom:2px dashed rgba(26,23,19,.35) !important;font-size:30px !important;padding-bottom:8px !important;margin-bottom:6px !important}
.fact-sheet .row{font-family:'Shabnam',sans-serif !important;font-size:22px !important;line-height:1.5 !important;padding:7px 0 !important;border-bottom:1px dashed rgba(26,23,19,.25) !important}
.fact-sheet .row b{font-family:'Shabnam',sans-serif !important;font-weight:700 !important}
.cover-stamp{left:18px !important;top:-16px !important;bottom:auto !important;background:#171512 !important;color:#FBF5EA !important;padding:7px 16px 5px !important;box-shadow:4px 4px 0 var(--acc) !important;font-size:18px !important;transform:rotate(-3deg) !important;border:0 !important;outline:none !important}

/* ---------- 02 scene ---------- */
.z-scene .kicker{color:var(--acc-fg) !important;opacity:.9}
.z-scene .kicker:before{background:currentColor !important}
.scene-time{font-size:180px !important;line-height:.95 !important;color:var(--acc-fg) !important;text-shadow:6px 6px 0 rgba(26,23,19,.16)}
.scene-place{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:25px !important;background:#FBF5EA !important;color:#1A1713 !important;display:inline-block !important;padding:5px 14px !important;margin-top:8px !important;transform:rotate(-1deg);box-shadow:4px 4px 0 rgba(26,23,19,.22)}
.scene-clock{border:3px solid var(--acc-fg) !important;opacity:.85;width:170px !important;height:170px !important;margin-bottom:8px !important}
.scene-clock i{background:var(--acc-fg) !important}
.scene-clock i+i{background:#FBF5EA !important}
.scene-clock b{background:#FBF5EA !important;border:2px solid #171512}
.scene-lead{font-family:'Shabnam',sans-serif !important;font-size:30px !important;line-height:1.8 !important;color:#1A1713 !important;background:#FBF5EA !important;border:2px solid #1A1713;box-shadow:8px 8px 0 rgba(26,23,19,.26);padding:20px 24px !important;margin-top:20px !important;transform:rotate(.5deg)}
.scene-lines{gap:12px !important;padding-top:16px !important}
.qstrip{background:#FBF5EA !important;color:#1A1713 !important;border:2px solid #1A1713 !important;border-right:0 !important;box-shadow:6px 6px 0 rgba(26,23,19,.25) !important;padding:13px 20px 11px !important;font-family:'Shabnam',sans-serif !important;font-size:28px !important;line-height:1.65 !important;font-weight:500 !important;transform:rotate(-.5deg)}
.qstrip:nth-child(2){margin-right:36px !important;border-right-color:#1A1713 !important;transform:rotate(.7deg)}
.qstrip:nth-child(3){margin-right:72px !important;border-right-color:#1A1713 !important;background:#1A1713 !important;color:#FBF5EA !important;transform:rotate(-.3deg)}
.qstrip .who{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:21px !important;color:var(--acc-text) !important;min-width:58px !important;border-bottom:2px solid currentColor}
.qstrip:nth-child(2) .who{color:var(--acc-text) !important}.qstrip:nth-child(3) .who{color:var(--acc-on-dark) !important}

/* ---------- 03 evidence ---------- */
.z-ev .ev-head .kicker{color:#1A1713 !important}
.ev-note{background:#1A1713 !important;color:#FBF5EA !important;border:0 !important;box-shadow:5px 5px 0 var(--acc) !important;font-family:'Shabnam',sans-serif !important;font-weight:500 !important;font-size:21px !important;line-height:1.55 !important;padding:11px 16px 9px !important;max-width:248px !important;border-radius:2px}
.ev-note:before{display:none !important}
.ev-note.n1{transform:rotate(2.4deg) !important}
.ev-note.n2{transform:rotate(-2deg) !important}
.ev-sheet{background:#FBF5EA !important;color:#1A1713 !important;border:2px solid #1A1713 !important;box-shadow:12px 12px 0 var(--acc) !important;transform:rotate(-1.2deg) !important;width:884px !important;padding:28px 34px 22px !important}
.ev-sheet .shead{border-bottom:2px dashed #1A1713 !important;padding-bottom:12px !important}
.ev-sheet .etitle{font-family:'Estedad',sans-serif !important;font-weight:900 !important;font-size:54px !important;line-height:1.25 !important;color:#1A1713 !important}
.ev-sheet .esub{font-family:'Shabnam',sans-serif !important;font-size:22px !important;color:#4F473D !important}
.ev-sheet .code{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:19px !important;border:2px solid #1A1713 !important;border-radius:999px;padding:5px 12px !important;background:#F3EBDD}
.ev-visual{margin-top:14px !important}
.ev-rows{border-top:2px dashed rgba(26,23,19,.35) !important;margin-top:12px !important}
.ev-rows .r{font-family:'Shabnam',sans-serif !important;font-size:24px !important;line-height:1.65 !important;border-bottom:1px dashed rgba(26,23,19,.25) !important;padding:8px 0 !important}
.ev-rows .r b{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;min-width:170px !important}
.chatline .b{font-family:'Shabnam',sans-serif !important;font-size:22px !important;background:#EFE6D7 !important;border:1.5px solid #1A1713 !important}
.chatline.hot .b{background:#F6D3C4 !important;border-color:var(--acc) !important}
.chatline .t{font-family:'Shabnam',sans-serif !important;font-size:19px !important;width:64px !important;color:#645B4F !important}
.mini-scan,.mini-shades,.mini-gauge,.mini-order,.mini-ship,.mini-invoice,.mini-stock{background:#EFE6D7 !important;border:2px solid #1A1713 !important;border-radius:2px}
.mini-scan .lab,.mini-gauge .gtext,.order-cell b,.mini-invoice .inv b{font-family:'Shabnam',sans-serif !important;font-weight:700 !important}
.mini-ship .ship-step{font-family:'Shabnam',sans-serif !important;font-weight:500 !important;font-size:20px !important}

/* ---------- 04 compare ---------- */
.z-cmp .kicker{color:#1A1713 !important}
.cmp-col{background:#FBF5EA !important;border:2px solid #1A1713 !important;box-shadow:8px 8px 0 var(--acc) !important;border-radius:2px}
.cmp-col.right{transform:rotate(1.3deg) !important}
.cmp-col.left{transform:rotate(-1.3deg) !important}
.cmp-head{border-bottom:2px dashed #1A1713 !important}
.cmp-head .tag{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;background:#1A1713 !important;color:#FBF5EA !important;border-radius:999px;padding:3px 11px 2px !important;font-size:18px !important}
.cmp-head h3{font-size:40px !important;line-height:1.25 !important;color:#1A1713 !important}
.cmp-row{font-family:'Shabnam',sans-serif !important;font-size:22px !important;line-height:1.55 !important;border-bottom:1px dashed rgba(26,23,19,.25) !important;padding:13px 0 !important}
.cmp-row .k{font-family:'Shabnam',sans-serif !important;font-size:21px !important;color:#645B4F !important}
.cmp-row .v{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;color:#1A1713 !important}
.cmp-col.left .cmp-row.bad{background:#F7D3C4 !important}
.cmp-col.left .cmp-row.bad .v{color:#9E2A0E !important}
.cmp-mid .neq{width:72px !important;height:72px !important;background:var(--acc) !important;color:var(--acc-fg) !important;border:0 !important;font-size:46px !important;box-shadow:4px 4px 0 #1A1713 !important}
.cmp-mid .thread{width:3px !important;background:repeating-linear-gradient(var(--acc) 0 8px,transparent 8px 15px) !important}
.cmp-ghost{font-family:'Lalezar',sans-serif !important;font-size:110px !important;bottom:6px !important;left:10px !important;color:transparent !important;-webkit-text-stroke:2px rgba(26,23,19,.16) !important}
.cmp-verdict{background:var(--acc) !important;color:var(--acc-fg) !important;font-size:40px !important;line-height:1.3 !important;padding:9px 20px 6px !important;box-shadow:5px 5px 0 #1A1713 !important;transform:rotate(-.7deg);border-radius:2px}
.cmp-verdict:before{content:none !important}
.cmp-note{font-family:'Shabnam',sans-serif !important;font-size:23px !important;line-height:1.7 !important;color:#4F473D !important}

/* ---------- 05 root cause ---------- */
.z-root .kicker{color:#1A1713 !important}
.root-statement{font-size:60px !important;line-height:1.38 !important;color:#1A1713 !important;max-width:950px}
.rnode{background:#FBF5EA !important;border:2px solid #1A1713 !important;box-shadow:5px 5px 0 rgba(26,23,19,.2) !important;min-height:206px !important;padding:16px 15px 14px !important}
.rnode:nth-child(even){transform:rotate(1deg)}
.rnode:nth-child(odd){transform:rotate(-1deg)}
.rnode .n{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:20px !important;color:var(--acc-text) !important}
.rnode .l{font-size:36px !important;line-height:1.25 !important;color:#1A1713 !important}
.rnode .s{font-family:'Shabnam',sans-serif !important;font-size:22px !important;line-height:1.55 !important;color:#5C5448 !important}
.rnode.broken{background:var(--acc) !important;border-color:#1A1713 !important;box-shadow:6px 6px 0 #1A1713 !important}
.rnode.broken .l,.rnode.broken .s,.rnode.broken .n{color:var(--acc-fg) !important}
.rconn{font-size:42px !important;color:#1A1713 !important}
.rconn.broken{color:var(--acc) !important}
.break-band{background:#FBF5EA !important;border:2px dashed #1A1713 !important;border-right:8px solid var(--acc) !important;padding:10px 18px !important;transform:rotate(-.5deg);box-shadow:4px 4px 0 rgba(26,23,19,.15)}
.break-band .bl{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;color:var(--acc-text) !important;font-size:20px !important}
.break-band .bt{font-family:'Shabnam',sans-serif !important;font-size:24px !important;color:#1A1713 !important}
.root-verdict{font-size:56px !important;line-height:1.3 !important;color:var(--acc-text) !important;margin-top:14px !important}

/* ---------- 06 cost poster ---------- */
.z-cost .kicker{color:#F4EDDF !important}
.z-cost .kicker:before{background:var(--acc) !important}
.cost-ghost{display:none !important}
.cost-word{font-family:'Lalezar',sans-serif !important;font-size:236px !important;line-height:1 !important;color:var(--acc-on-dark) !important;margin-top:4px !important;text-shadow:5px 5px 0 rgba(244,237,223,.16)}
.cost-rule{background:var(--acc) !important;height:7px !important;width:130px !important;margin:14px 0 22px !important}
.cost-lead{font-family:'Shabnam',sans-serif !important;font-size:31px !important;line-height:1.85 !important;color:#F4EDDF !important}
.cost-impacts{background:#FBF5EA !important;color:#1A1713 !important;padding:18px 22px 14px !important;transform:rotate(1.2deg);box-shadow:8px 8px 0 var(--acc) !important;border:2px solid #1A1713}
.imp{font-family:'Shabnam',sans-serif !important;font-size:25px !important;line-height:1.6 !important;border-bottom:2px dashed rgba(26,23,19,.25) !important;color:#1A1713 !important;padding:10px 0 !important}
.imp .dot{background:var(--acc) !important}
.z-cost .cost-note{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:26px !important;color:#F4EDDF !important;border-top:2px dashed rgba(244,237,223,.4) !important;padding-top:14px !important}

/* ---------- 07 rule ---------- */
.z-rule .kicker{color:#1A1713 !important}
.stamp-ink{border:0 !important;outline:none !important;border-radius:999px;background:var(--acc) !important;color:var(--acc-fg) !important;font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:19px !important;padding:8px 17px 6px !important;box-shadow:4px 4px 0 #1A1713 !important;transform:rotate(3deg) !important}
.rule-statement{font-size:92px !important;line-height:1.22 !important;color:#1A1713 !important;margin-top:14px !important;max-width:970px}
.rule-points{gap:14px 28px !important;margin-top:auto !important}
.rule-point{border-top:3px solid #1A1713 !important;padding-top:8px !important}
.rule-point .num{font-size:34px !important;color:var(--acc-text) !important;line-height:1}
.rule-point .pt{font-size:42px !important;line-height:1.28 !important;color:#1A1713 !important;margin-top:0 !important}
.rule-point .pd{font-family:'Shabnam',sans-serif !important;font-size:23px !important;line-height:1.65 !important;color:#4F473D !important;margin-top:3px !important}
.rule-foot{border-top:2px dashed #1A1713 !important;font-family:'Shabnam',sans-serif !important;font-size:19px !important;color:#5C5448 !important;padding-top:9px !important;margin-top:14px !important}
.rule-foot b{font-size:24px !important;color:#1A1713 !important}

/* ---------- 08 morvariz record ---------- */
.z-mv .mv-kicker span{font-size:32px !important;color:var(--acc-text) !important}
.z-mv .mv-kicker b{font-family:'Shabnam',sans-serif !important;font-weight:500 !important;font-size:20px !important;color:#645B4F !important}
.z-mv .brandsm{filter:grayscale(1) contrast(1.2);border-radius:50% !important;width:26px !important;height:26px !important}
.mv-ghost{font-family:'Lalezar',sans-serif !important;font-size:150px !important;bottom:340px !important;left:8px !important;color:transparent !important;-webkit-text-stroke:2px var(--acc) !important;opacity:.28 !important;transform:rotate(-4deg)}
.mv-statement{font-size:56px !important;line-height:1.42 !important;color:#1A1713 !important}
.mv-ledger{background:#FBF5EA !important;border:2px solid #1A1713 !important;box-shadow:10px 10px 0 var(--acc) !important;transform:rotate(.5deg)}
.mv-ledger:before{right:127px !important;background:var(--acc) !important;width:2px !important;opacity:.45}
.mv-row{border-bottom:2px dashed rgba(26,23,19,.25) !important;padding:13px 18px !important;grid-template-columns:92px 26px 126px 1fr 88px !important}
.mv-row .t{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:21px !important;color:var(--acc-text) !important}
.mv-row .dot{background:var(--acc) !important;border:2px solid #1A1713 !important;width:15px !important;height:15px !important}
.mv-row .who{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:23px !important;color:#1A1713 !important}
.mv-row .txt{font-family:'Shabnam',sans-serif !important;font-size:24px !important;line-height:1.55 !important;color:#2D2822 !important}
.mv-row .pill{background:var(--acc) !important;color:var(--acc-fg) !important;border:0 !important;border-radius:999px !important;font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:19px !important;padding:2px 11px 1px !important}
.mv-footer{font-family:'Shabnam',sans-serif !important;font-size:25px !important;line-height:1.65 !important;color:#4F473D !important;border-right:7px solid var(--acc) !important;padding-right:16px !important;margin-top:16px !important}

/* ---------- 09 bench card ---------- */
.z-bench .kicker{color:#1A1713 !important}
.bench-side{color:var(--acc-fg) !important;font-family:'Manrope',sans-serif !important;font-weight:800 !important;font-size:16px !important;letter-spacing:.14em !important;opacity:.75;right:2px !important}
.bench-card{width:884px !important;background:#FBF5EA !important;color:#1A1713 !important;border:2px solid #1A1713 !important;box-shadow:14px 14px 0 #1A1713 !important;transform:rotate(-1.6deg) !important;padding:36px 42px 24px !important}
.bench-tape{background:#F2D486 !important;border:0 !important;box-shadow:2px 2px 0 rgba(26,23,19,.18) !important;transform:rotate(2.2deg) !important}
.bench-punch i{background:var(--acc) !important;border:1.5px solid #1A1713}
.bench-title{font-size:58px !important;line-height:1.28 !important;color:#1A1713 !important}
.bench-items{margin-top:16px !important;border-top:3px solid #1A1713 !important}
.bench-item{gap:16px !important;padding:13px 0 !important;border-bottom:2px dashed rgba(26,23,19,.3) !important}
.bench-item .box{width:34px !important;height:34px !important;border:3px solid #1A1713 !important;border-radius:4px}
.bench-item:first-child .box:after{content:none !important}
.bench-item .bt{font-family:'Shabnam',sans-serif !important;font-weight:500 !important;font-size:28px !important;line-height:1.65 !important;color:#1A1713 !important}
.bench-foot{border-top:2px solid #1A1713 !important;padding-top:12px !important;margin-top:14px !important}
.bench-foot .bar{background:repeating-linear-gradient(90deg,#1A1713 0 2px,transparent 2px 6px,#1A1713 6px 9px,transparent 9px 14px) !important}
.bench-foot span{font-family:'Shabnam',sans-serif !important;font-weight:500 !important;font-size:19px !important;color:#5C5448 !important}

/* ---------- 10 closing ---------- */
.z-close .kicker{color:#F4EDDF !important}
.z-close .kicker:before{background:var(--acc) !important}
.z-close .close{flex:1;min-height:0;height:auto !important}
.close-ghost{font-family:'Lalezar',sans-serif !important;font-size:150px !important;bottom:110px !important;color:transparent !important;-webkit-text-stroke:2px var(--acc) !important;opacity:.42 !important;transform:rotate(-3deg);left:16px !important}
.close-quote{font-size:84px !important;line-height:1.28 !important;color:#F4EDDF !important;margin-top:6px !important;max-width:950px}
.close-rule{width:140px !important;height:8px !important;background:var(--acc) !important;margin:20px 0 18px !important}
.close-cta{font-family:'Shabnam',sans-serif !important;font-size:28px !important;line-height:1.75 !important;color:#F4EDDF !important;border-right:8px solid var(--acc) !important;padding-right:20px !important;max-width:860px}
.close-bottom{border-top:2px dashed rgba(244,237,223,.35) !important;padding-top:12px !important}
.close-next span{font-family:'Shabnam',sans-serif !important;font-size:18px !important;color:#BDB2A2 !important}
.close-next b{font-size:36px !important;color:var(--acc-on-dark) !important;line-height:1.3}
.close-brand{font-family:'Manrope',sans-serif !important;font-weight:800 !important;font-size:24px !important;color:#F4EDDF !important;letter-spacing:.08em !important}
.close-brand i{font-family:'Shabnam',sans-serif !important;font-size:19px !important;color:#BDB2A2 !important;letter-spacing:0 !important}
.scene,.root,.cost,.rule,.mv,.close{justify-content:space-between !important}
.scene-lines,.root-map,.mv-ledger,.rule-points,.cost-note,.close-bottom{margin-top:0 !important}
.z-cover .cover{justify-content:space-between}
.z-cover .cover-bottom{margin-top:0 !important}
.cover-title,.root-statement,.root-verdict,.mv-statement,.close-quote,.rule-statement{text-wrap:balance}
.bench-punch{display:none !important}
.bench-foot .bar{display:none !important}
.z-scene .case-tag,.z-bench .case-tag{color:var(--acc-fg) !important;opacity:.85}
.order-cell.empty b{color:var(--acc-text) !important}
.cmp{justify-content:space-between !important}
.cmp-grid{flex:none !important}
.cmp-col{min-height:500px}
.cmp-row{padding:20px 0 !important}
.halftone{opacity:.12 !important}
.ev-sheet .etitle{font-size:48px !important;line-height:1.3 !important;text-wrap:balance}
.cover-hook{text-wrap:balance}
/* --- v019 review fixes: fit, contrast, small-text floor, dedup furniture --- */
.rail-bottom{font-size:20px !important}
.rail-bottom .pg{font-size:20px !important}
.rail-bottom .end{font-size:20px !important;letter-spacing:.04em !important}
.case-tag{font-size:20px !important}
.cover-art .art-index,.cover-art .art-cap{font-size:20px !important}
.cover-stamp{font-size:20px !important;top:-24px !important}
.cover-ghost{display:none !important}
.ev-sheet .code{font-size:20px !important}
.stamp-ink,.rule-foot,.bench-foot span,.close-next span,.close-brand i{font-size:20px !important}
.rnode .l{font-size:32px !important;line-height:1.3 !important}
.rnode.broken .s{color:#0F0E0D !important}
.mv-row{grid-template-columns:92px 26px 112px 1fr 96px !important}
.mv-row .txt{text-wrap:balance}
.mv-row .pill{font-size:20px !important;padding:2px 11px 1px !important}
.imp{font-size:26px !important}
.imp span:last-child{text-wrap:balance}
.rule-point .pd{text-wrap:balance}
.z-scene .case-tag,.z-bench .case-tag{color:var(--acc-fg) !important;opacity:1 !important}
.z-scene .rail-bottom,.z-bench .rail-bottom{color:var(--acc-fg) !important}
.z-scene .rail-bottom .pg,.z-bench .rail-bottom .pg{color:var(--acc-fg) !important}
.z-scene .rail-bottom .end,.z-bench .rail-bottom .end{opacity:.92 !important}
.bench-side{writing-mode:vertical-rl;transform:translateY(-50%) rotate(180deg) !important;right:8px !important;top:50% !important;font-size:18px !important;color:var(--acc-fg) !important;opacity:.9 !important}
.cmp-row .k{flex:0 0 auto !important;white-space:nowrap !important;min-width:max-content !important;word-break:keep-all !important}
.cmp-row{gap:10px !important}
.z-rule .rule-foot b{display:none !important}
.z-rule .rule-foot{justify-content:flex-start !important}
.z-mv .mv-ghost{top:148px !important;bottom:auto !important;left:14px !important;font-size:116px !important;opacity:.24 !important}
.z-cmp .cmp-grid{flex:1 1 auto !important;align-items:center}
.z-cmp .cmp-col{min-height:560px !important}
.z-cmp .cmp-row{padding:24px 0 !important}
.cmp-ghost{bottom:-28px !important;font-size:96px !important;-webkit-text-stroke:2px rgba(26,23,19,.10) !important}
.close-ghost{font-size:120px !important;bottom:134px !important;opacity:.28 !important;left:14px !important}
.close-next b{font-size:30px !important;max-width:560px}
.z-bench .bench-foot{justify-content:flex-end !important}
`;
};
