# 05 — Persian Typography / RTL Review — CR-019 «دسترسی‌ها و نقش‌ها»

**Agent:** 05 — Persian Typography / RTL Engineer  
**Rendered set inspected:** `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-019-access/01.jpg` … `10.jpg` (1080×1350, all 10 slides viewed full-size + zoomed crops).  
**Source inspected:** `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` (CR-019 block, lines 1004–1128), `compose-case-room.cjs`, `case-room-zine-style.cjs`.  
**No source or image files were edited.** Only this report was written.

## Score: **7 / 10**

Persian shaping, ZWNJ integrity, and Latin-token bidi are **clean** — no broken letters, no reversed tokens, no clipped diacritics/descenders. The score is held down by layout-fit problems (cost word past the 40px margin, 3-line node title, 2-line chat labels), several single-word orphan wraps, functional metadata under 20px, low-contrast metadata on the orange slides (02/09), and one hidden microtext element on slide 09.

| Area | Score | Note |
|---|---:|---|
| Shaping / ZWNJ integrity | 9/10 | All ZWNJ forms verified; Shabnam's ZWNJ gap is very tight at 22–25px |
| Bidi with Latin / digits | 9/10 | CR-019, Morvariz, Persian ۰۸:۴۰, `=` all render in correct order |
| Display type / Lalezar use | 8/10 | Estedad 900 carries cover/quote well; Lalezar only on cost word + ghosts |
| Fit / wraps / clipping | 6/10 | Slide 03 labels, slide 05 node, slide 06 cost word, slide 08 row 1 |
| Small text at 1080 | 5/10 | Many functional labels are 15–19px |
| Contrast | 6/10 | Orange-slide folio/footer and broken-node sub-copy fail normal-text AA |

---

## 1. ZWNJ and Persian shaping — PASS (no string fix required)

- **Slide 05 «هیچ‌کس نمی‌دانست»:** the source contains real U+200C (`هیچ‌کس` = 1 ZWNJ, `نمی‌دانست` = 1 ZWNJ; total 2 in `root.statement`). Zoomed inspection confirms correct **joined/non-joined forms**: final `چ` with its bowl/tail, detached initial `ک`, and final `ی` in `نمی` — identical to a reference render with ZWNJ, and clearly different from a no-ZWNJ render where `چ` joins `ک`. **Not broken.**
- Other ZWNJ words checked and correctly shaped: slides 01 (`می‌چرخید`), 03 (`بی‌نام`, `دست‌به‌دست`, `می‌شد`, `می‌کند`), 05 (`بی‌صاحب`, `بی‌اعتبار`), 06 (`پاسخ‌گویی`), 07 (`بخش‌هایی`, `تصمیم‌های`), 08 (`بخش‌های`, `می‌شود`, `دست‌به‌دست`, `می‌چرخد`), 09 (`می‌خواند`, `می‌شود`), 10 (`نمی‌برد`, `می‌کند`, `پرونده‌های`).
- **Legibility caveat (not a defect):** Shabnam's ZWNJ advance is very narrow. At the 22–25px body sizes used on slides 03 and 08 (`دست‌به‌دست`, `می‌شود`, `می‌چرخد`, `پی‌بردن`), compounds read almost as one cluster at feed size even though shaping is correct. Do **not** replace ZWNJ with a normal space; if more air is wanted, raise those body sizes (e.g. chat bubbles 22→24px) rather than editing strings.

## 2. Bidi with Latin tokens — PASS

- **Slide 02 «۰۸:۴۰»:** Persian digits render in correct LTR visual sequence `۰۸:۴۰` (not reversed); Estedad 900 at 180px shows no clipping or collision with the kicker.
- **CR-019 / EX-01 / CASE ROOM / MORVARIZ:** slide 01 fact-sheet row, slide 03 code pill, slide 07 footer, slide 08 kicker (`ONE CASE RECORD · CR-019 / MORVARIZ`), slide 10 brand lockup all display in correct order. No stray bidi marks.
- **Slide 08 statement:** `در Morvariz هر نقش مجموعه‌ای…` flows correctly; the inline Latin token does not break the RTL sentence.
- **Slide 06 note:** `دسترسی مشترک = پاسخ‌گویی نامعلوم` keeps `=` in the right place.
- **Times on slide 08** (`۰۹:۱۰`, `۰۹:۱۸`, `۰۹:۲۵`, `۰۹:۳۰`) align correctly in the fixed 92px column.

## 3. Lalezar and display type

- **Cover title and closing quote do NOT use Lalezar.** `case-room-zine-style.cjs` lines 28–37 assign Estedad 800/900 to `.cover-title`, `.close-quote`, `.rule-statement`, `.root-statement`, etc. Lalezar is only on `.cost-word`, `.mv-ghost`, `.close-ghost`, `.cover-ghost`, `.cmp-ghost` (line 38 and individual rules).
- **Verdict:** Estedad 900 handles both «کلید کار دست کیست؟» (slide 01, 124px, 2 balanced lines) and «رمز مشترک کار را جلو نمی‌برد؛ فقط صاحبش را پنهان می‌کند.» (slide 10, 84px, 3 lines) very well — no clipping, good ink trap/descender clearance. **Keep Estedad here.** Lalezar's ultra-wide, single-weight strokes would make a 2-line cover title and 3-line quote risk overflow and would lose the crisp editorial voice.
- **Lalezar on slide 06 «حساب مشترک»:** glyph shaping, dots (`ش`/`ت`), and spacing are clean; no collisions. Its only problem is **fit** (see 4.1). Slide 04 Lalezar outline ghosts (`مشترک`, `شخصی`) also shape correctly; their bottom crop is intentional watermark styling.
- **Cover ghost «۰۱۹» (Lalezar 340px, 13% opacity):** only a pale blob peeks out behind the fact sheet at slide 01 (~x 290–375, y 925–985); it does not read as «۰۱۹». Low priority: either lift/reposition it or remove it.

---

## 4. Defects and exact fixes

### 4.1 [High] Slide 06 — «حساب مشترک» overruns the 40px content margin

- **Evidence:** `compose-case-room.cjs` lines 800–801 compute `visible = 10` chars and `wordSize = floor(940 / (10 × 0.44)) = 213px` (inline `style` wins over zine's `236px !important`). Measured in Chromium with Lalezar: `213px` string width = **1031.6px** inside a **1000px** content box (`1080 − 2×40`). Rendered ink bbox = **x 16…1032** → only **16px** left safe margin vs the 40px grid (layout box starts at x≈8px).
- **Fix (generator, not zine CSS):** `compose-case-room.cjs` line 801, change the empirical char factor `0.44` → `0.49`:
  ```js
  const wordSize = Math.min(232, Math.max(84, Math.floor(940 / (Math.max(4, visible) * 0.49))));
  ```
  → `191px`; measured width ≈ **925px**, inside the 940px target and the 1000px box. (Do not rely on editing `.cost-word{font-size:236px}` in zine; the inline style overrides it.)

### 4.2 [High] Slide 03 — chat labels «تکنسین جدید» and «لیست قیمت» wrap awkwardly

- **Evidence:** `.chatline .t` is a **64px** column at Shabnam 700 19px. Measured label widths: «تکنسین جدید» = **110.8px**, «لیست قیمت» = **99.3px**. Both exceed 64px and break as «تکنسین / جدید» and «لیست / قیمت».
- **Fix:** `case-room-zine-style.cjs` line 117, replace with:
  ```css
  .chatline .t{font-family:'Shabnam',sans-serif !important;font-size:20px !important;width:120px !important;white-space:nowrap;color:#645B4F !important}
  ```
  At 20px the labels measure **116.7px** and **104.6px**, fitting 120px on one line. Longest bubble is only 321.9px (22px) inside the sheet's ~816px inner width, so no bubble wrap risk.

### 4.3 [High] Slide 05 — node 02 «ورود تکنسین جدید» wraps to 3 lines

- **Evidence:** `.rnode .l` is Estedad 800 36px inside a ~194.5px inner width. Measured «ورود تکنسین» = **198.4px** (misses the line by only ~4px), forcing `ورود / تکنسین / جدید`. The 3-line title pushes sub-copy «با حساب همکار» lower than the sub-copy of nodes 01/03/04 and makes the row look uneven.
- **Fix:** `case-room-zine-style.cjs` line 149, change to:
  ```css
  .rnode .l{font-size:32px !important;line-height:1.3 !important;color:#1A1713 !important}
  ```
  At 32px «ورود تکنسین» = **176.4px** and «تکنسین جدید» = **186px** → max 2 lines, sub-copy aligns. (Alternatively 34px works for «ورود تکنسین» = 187.4px; 32px is safer.)
- **Related contrast fix (slide 05 broken node):** `.rnode.broken .s` is 22px regular cream `#FBF3E4` on orange `#E4491F` = **3.61:1**, below the 4.5:1 normal-text AA threshold. Add after line 152:
  ```css
  .rnode.broken .s{color:#0F0E0D !important}
  ```
  `#0F0E0D` on `#E4491F` = **4.84:1**. Keep `.rnode.broken .l` and `.n` cream (large/bold passes).

### 4.4 [High] Slide 08 — long ledger rows: row 1 orphans «تولید» by 1px

- **Evidence:** text column = 960px row inner − (92 + 26 + 126 + 88) = **628px**. Row 1 full string (`برای تکنسین جدید نقش ساخت؛ فقط دیدن پرونده و بخش تولید`) measures **629px** at 24px — it wraps only because it is **1px** too long, leaving «تولید» alone on line 2. Row 4 measures **770.9px** and splits unevenly («برایش باز نیست» on line 2).
- **Fix:** `case-room-zine-style.cjs` line 192 and 197:
  ```css
  .mv-row{grid-template-columns:92px 26px 112px 1fr 96px !important}
  .mv-row .txt{text-wrap:balance}
  .mv-row .pill{font-size:20px !important;padding:2px 11px 1px !important}
  ```
  New text column = 960 − (92+26+112+96) = **634px** → row 1 (629px) fits on one line. Widening the pill column to 96px fits the 20px «دسترسی» pill (measured 92.8px incl. padding); shrinking `who` to 112px still fits «تکنسین». `text-wrap:balance` makes row 4 split into two even lines instead of a short tail. (`right:127px` divider line is unaffected.)

### 4.5 [High] Orphan lines on slides 06 and 07

- **Slide 06 impacts:** available text width ≈ **388px** (impacts card inner 413.9px − dot 12 − gap 14). Measured sentences at 25px = **410.8 / 411.1 / 421.1px**, so each wraps with a single trailing word («شد», «گذاشت», «شد»). Add to `case-room-zine-style.cjs` after line 168:
  ```css
  .imp span:last-child{text-wrap:balance}
  ```
- **Slide 07 rule points:** column width = (1000 − 28)/2 = **486px** at 23px. Point 02 measures **528.8px**, point 03 **507.5px** → single-word tails «شود.» and «دارند.». Add after line 180:
  ```css
  .rule-point .pd{text-wrap:balance}
  ```

### 4.6 [High] Functional text under 20px (all slides)

At 1080×1350, 15–19px text becomes ~5–6px on a phone feed. Current under-20px sizes from `case-room-zine-style.cjs`:

| Selector | Current | Where |
|---|---:|---|
| `.rail-bottom` / `.pg` / `.end` | 17 / 19 / 15px | every slide footer |
| `.case-tag` | 19px | top-left folio, every slide |
| `.cover-art .art-index` / `.art-cap` | 15 / 19px | slide 01 |
| `.cover-stamp` | 18px | slide 01 |
| `.ev-sheet .code` | 19px | slide 03 |
| `.chatline .t` | 19px | slide 03 |
| `.stamp-ink` | 19px | slide 07 |
| `.rule-foot` | 19px | slide 07 |
| `.mv-row .pill` | 19px | slide 08 (fixed with 4.4) |
| `.bench-side` | 16px | slide 09 (currently invisible; see 4.7) |
| `.bench-foot span` | 19px | slide 09 |
| `.close-next span` / `.close-brand i` | 18 / 19px | slide 10 |

**Fix:** append to `buildZineCss` (before the closing backtick, after line 244):

```css
.rail-bottom{font-size:20px !important;line-height:1.4 !important}
.rail-bottom .pg{font-size:20px !important}
.rail-bottom .end{font-size:20px !important;letter-spacing:.04em !important}
.case-tag{font-size:20px !important}
.cover-art .art-index{font-size:20px !important}
.cover-art .art-cap{font-size:20px !important}
.cover-stamp{font-size:20px !important}
.ev-sheet .code{font-size:20px !important}
.stamp-ink{font-size:20px !important}
.rule-foot{font-size:20px !important}
.bench-foot span{font-size:20px !important}
.close-next span{font-size:20px !important}
.close-brand i{font-size:20px !important}
```

Feasibility measured: rail footer (20px end = 215px + 20px mid = 253.9px + page + gaps) fits 1000px easily; cover stamp 20px = 203px text + padding fits the fact sheet; art index 20px = 225.7px fits the 392px art box; rule foot 20px = 345.3px fits. Re-run the generator and confirm the existing overflow warnings stay zero (rail footer grows ~2.5px).

### 4.7 [Medium] Contrast on orange slides 02 and 09

Measured WCAG ratios on `#E4491F`:

| Element | Colors | Ratio | Size/weight | Result |
|---|---|---:|---|---|
| `.z-scene .case-tag`, `.z-bench .case-tag` (line 236) | `#FBF3E4` at 85% on `#E4491F` | **2.98:1** | 19px/500 | **Fail** (needs 4.5) |
| `.rail-bottom` on `.z-scene`/`.z-bench` (`--zmuted` = rgba(26,23,19,.6)) | composited `#6B2B18` on `#E4491F` | **2.66:1** | 17px/15px normal | **Fail** |
| `.rail-bottom .pg` on orange | `#FBF3E4` on `#E4491F` | 3.61:1 | 19px bold | Passes large only, still weak |
| `.z-scene .kicker` (opacity .9) | `#F9E2D0` on `#E4491F` | 3.19:1 | 22px bold | Passes large AA; marginal |
| Slide 01 hook / slide 04 verdict | `#FBF3E4` on `#E4491F` | 3.61:1 | 30px/40px | Passes large AA |
| Slide 07 `.stamp-ink` | `#FBF3E4` on `#E4491F` | 3.61:1 | 19px bold | Passes large bold only |

**Fix:** replace line 236 of `case-room-zine-style.cjs` and add after it:

```css
.z-scene .case-tag,.z-bench .case-tag{color:#0F0E0D !important;opacity:1 !important}
.z-scene .rail-bottom,.z-bench .rail-bottom{color:#0F0E0D !important}
.z-scene .rail-bottom .pg,.z-bench .rail-bottom .pg{color:#0F0E0D !important}
.z-scene .rail-bottom .end,.z-bench .rail-bottom .end{opacity:1 !important}
```

`#0F0E0D` on `#E4491F` = **4.84:1** (passes 4.5 normal text). Optional: `.z-scene .kicker{opacity:1 !important}` lifts it to 3.61:1.

### 4.8 [Medium] Slide 09 — `bench-side` microtext is rendered but invisible

- **Evidence:** In the rendered 09.jpg the right orange strip is empty. `.bench-side` is positioned `right:2px; top:50%; transform:translateY(-50%) rotate(-90deg)` with auto width (~361px at 16px). `rotate(-90deg)` rotates around the center of its 361px-wide box, moving the text to x≈825px, behind the later-painted `.bench-card`; it is covered. (Source `case-room-zine-style.cjs` line 202.)
- **Fix:** replace line 202 with a vertical-writing layout so the label stays in the right strip:
  ```css
  .bench-side{writing-mode:vertical-rl;transform:translateY(-50%) rotate(180deg) !important;right:8px !important;top:50% !important;font-family:'Manrope',sans-serif !important;font-weight:800 !important;font-size:18px !important;letter-spacing:.14em !important;color:var(--acc-fg) !important;opacity:.9}
  ```
  (Decorative spine kept at 18px bold; cream `#FBF3E4` on orange is 3.61:1, acceptable for non-essential decoration, or use `#0F0E0D` for 4.84:1.)

---

## 5. Slide-by-slide scorecard

| Slide | Typography / RTL verdict |
|---|---|
| **01 Cover** | Good. Estedad 900 title & hook are balanced, no clipping. `CR-019` / Persian fact-sheet rows bidi-clean. Issues: 15–19px art index/caption/stamp/footer; cover ghost «۰۱۹» unreadable blob; hook 3.61:1 passes large AA. |
| **02 Scene** | Good shaping/time; «۰۸:۴۰» correct; lead and qstrips wrap cleanly. Issues: top folio 2.98:1 and footer 2.66:1 on orange; 15–19px footer; kicker 3.19:1 marginal. |
| **03 Evidence 01** | Title «هیچ‌کس» ZWNJ correct. Issues: «تکنسین جدید» / «لیست قیمت» wrap to 2 lines in 64px column; code 19px; footer small. Notes fit cleanly. |
| **04 Compare** | Clean. Both card titles fit, highlighted rows contrast fine (5.40 value / 4.78 label on `#F7D3C4`), verdict passes large AA. No clipping. Only footer/tag sizes. |
| **05 Root cause** | ZWNJ **verified correct** in «هیچ‌کس نمی‌دانست» (final چ, initial ک, final ی). Issues: node 02 3-line wrap (misses fit by 4px); broken-node sub 3.61:1 at 22px normal; node sub positions uneven. |
| **06 Cost** | Lalezar «حساب مشترک» shapes well but **1031.6px in 1000px box**, ink x=16…1032. Impacts orphan 1 word each; «پاسخ‌گویی», «=» bidi fine; note/pills small. |
| **07 Rule** | Statement strong; points 02/03 orphan «شود.»/«دارند.»; stamp 19px; footer 19px & mixed `CR-019` bidi correct. |
| **08 Morvariz** | Statement with `Morvariz` bidi-correct; kicker order correct; row 1 wraps off by 1px orphaning «تولید»; row 4 uneven; times/pills fine; pill 19px. |
| **09 Bench** | Title/checklist fit, «واقعاً» diacritic intact, no wrap. Issues: top folio 2.98:1, footer 2.66:1, 15–19px; `bench-side` spine text hidden behind card. |
| **10 Closing** | Quote & CTA clean, no clipping; next-episode title is 594px and fits one line; `CASE ROOM` ghost sits clear of text. Issues: 15–19px footer / «قسمت بعد» / brand subline. |

## 6. Recommended fix order

1. **Slide 06 cost word** — `compose-case-room.cjs` line 801 factor `0.44 → 0.49` (only true margin overflow).
2. **Slide 03 chat labels** + **slide 05 node title** + **slide 08 ledger columns** — CSS in `case-room-zine-style.cjs` (4.2–4.4).
3. **Orphans & contrast** — `.imp span:last-child`, `.rule-point .pd`, `.rnode.broken .s`, orange-slide case-tag/rail colors (4.3, 4.5, 4.7).
4. **Minimum 20px metadata + slide 09 spine visibility** (4.6, 4.8).
5. Re-run `compose-case-room.cjs --only=cr-019-access`, re-inspect 01–10 at full size, confirm no overflow warnings and re-check slide 06 left margin.

**Do not change:** ZWNJ strings, cover/closing display font (keep Estedad 900), bidi order of existing Latin/digit tokens.
