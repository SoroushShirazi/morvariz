# Review 019 — Creative Director (Agent 01)

**Episode:** CASE ROOM CR-019 «دسترسی‌ها و نقش‌ها» — *کلید کار دست کیست؟*
**Assets inspected:** `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-019-access/01.jpg` … `10.jpg` (all 10, full size), plus comparison episodes `cr-001`, `cr-013`, `cr-015`, `cr-018` (covers, scene, evidence, compare, root, cost, rule, closing) to check series conventions.
**Sources read:** `case-room-data.cjs` (cr-019 object, L1004–1129), `compose-case-room.cjs` (incl. `motif.access` L559–572 and `VOLUMES` L892–896), `case-room-zine-style.cjs`, draft `2026-12-30-case-room-019-access.json`, skill `.agents/skills/anti-slop-instagram/SKILL.md`.

---

## Bottom line

**Overall score: 7 / 10.**

The copy is the strongest part of this episode: the title, cover hook and closing quote are sharp, concrete and free of AI-slop vocabulary. The craft (newsprint grain, tape, cut-paper slips, type scale) is intact. But as **episode 19 — the start of a "new season"** it is the most template-bound entry so far: the exact same skeleton as cr-013/cr-015/cr-018, the volume identity silently fell back to **Vol 1 («دفتر اول», vermilion)** while the cover stamp claims «فصل تازه», the padlock/key motif reads weakly and appears on only one slide, and the same two rules are restated almost verbatim on slides 7, 8 and 9. The episode reads like "another good episode of the old volume", not the opener of a new one.

### Dimension scores

| Dimension | Score | Verdict |
|---|---|---|
| Art direction | **7 / 10** | Zine system executed competently; cost poster (06), rule (07), bench card (09) and closing (10) carry real editorial weight. Hurt by broken season identity (Vol 1 fallback), 15–20px edge-hugging on the cost word, bad ghost-text collision on 04, and half-empty evidence sheet on 03. |
| Visual variety / rhythm vs episodes 001–018 | **5 / 10** | Weakest dimension. Slide 02 is the cr-015 scene skeleton on the same flat accent; 04 is cr-018's compare; 05 is cr-015's root; 07 is cr-013's rule; 09/10 are unchanged templates. Only the cover art and the cost word differ. Nothing rotates cut-paper placement, image tone or anchors. Skill explicitly warns: *"Avoid repeating the same skeleton feel."* |
| Hierarchy | **7 / 10** | Phone-readable overall (cover 124px, statement 56–60px, body 24–30px). Dings: slide 03 wrapped labels + tiny bubble text; slide 04 ghost word competing with the last row; slide 06 word crowding trim edges; slide 08 dense two-line ledger rows; orphan single words in slide 07 points. |
| 'Access / padlock' motif readability | **5 / 10** | Padlock on the cover reads; the **key does not** — tiny, rotated into the lock body, round bow + two nubs reads as a magnifier/lollipop. And the motif stops at slide 01; no lock/key echo on slides 02, 05, 07 or 10 where the copy literally talks about «کلید». |
| Title / hook strength | **8 / 10** | «کلید کار دست کیست؟» is the best cover title of the series so far — a concrete question, not a slogan. Cover hook is a real scene in two lines. Closing quote is a keeper. Deductions only for a flat CTA on 10 and repetitive rule copy on 7–9. |
| Cheap / templated / AI-slop feel | **6 / 10** | No copy slop (no fake numbers, no «راهکار یکپارچه» buzzwords). But it feels **templated**: 4× repeated metadata on the cover, «X = Y» cost-note formula reused again, duplicated «قسمت بعد / قسمت بعد: …» on 10, generic next-episode line, verbatim rule repetition across 7/8/9. Nothing looks cheap-asset; it looks auto-generated from the same skeleton. |

---

## Slide-by-slide verdict (which slides are below 8/10)

| # | Slide | Score | Below 8? | Why |
|---|---|---|---|---|
| 01 | Cover | **7.5** | yes | Great title + hook. Broken season/volume signal: header says «دفتر اول ● پروندهٔ ۰۱۹» while the stamp says «پروندهٔ ۰۱۹ · فصل تازه»; accent is Vol 1 vermilion, identical to eps 001–006. Fact sheet repeats the same four metadata points already in rail/eyebrow/stamp («پروندهٔ ۰۱۹» appears 4×). Key drawing is weak (see motif). ~300px dead band in the middle (series-wide, but amplified here because the title is only 2 lines). Cover hook strip is cream-on-vermilion ≈ 3.6:1 contrast — passes only as large text and reads thin at phone scale. |
| 02 | Scene | **7.0** | yes | Clear, readable dialogue strips with a good dark third punchline («آن روز من سر کار نبودم.»). But it is cr-015's layout on flat vermilion with ~190px and ~140px of empty orange in the middle; flat accent at this size feels like a poster background, not a room. «صبح» is a generic kicker; the access motif has no prop here (a login slip / shared-password scribble would anchor it). Both clock hands read nearly parallel pointing left — fine, but the clock is decoration, not information. |
| 03 | Evidence | **6.0** | yes | **Wrong metaphor + weak composition.** `visual:'chatrows'` renders the four findings as chat bubbles with a small label on the right («پذیرش», «تکنسین جدید», «ترخیص», «لیست قیمت»). This is an access log / account history, not a chat — the bubbles imply reception *said* «رمز بین سه نفر دست‌به‌دست می‌شد». Labels «تکنسین جدید» and «لیست قیمت» wrap to two lines in a 64px column (ragged). Short right-aligned bubbles leave ~45% of the paper sheet blank on the left; the sheet looks half-finished, not composed. Headline «هر کار با یک حساب، به نام هیچ‌کس» is strong and should stay. |
| 04 | Compare | **7.0** | yes | Strong verdict bar («دسترسی مشترک یعنی امضای بی‌نام») and correct RTL order (bad column first on the right, matching cr-018). Problems: the giant ghost words «مشترک» / «شخصی» sit **directly under the last row** («فقط امکانات پرتال» / «دسترسی نامشخص») and visually collide with the text, and they merely repeat the pill tags — pure decoration with no payoff. Row 4 is filler: «دسترسی نامشخص» vs «فقط امکانات پرتال» isn't a real failure (unlike «رمز همکار» / «هر حسابی که باز باشد»), and `bad:false` leaves it unhighlighted so the left card's red block stops a row early. Wording «هر حسابی که باز باشد» is awkward. Large dead bands above and below the cards (series skeleton). |
| 05 | Root cause | **6.5** | yes | Statement and verdict are sharp. But the **logic is mismatched**: the red/broken node is ۰۳ «ترخیص ثبت شد», while the break band says «بین هر نقش و حساب شخصی‌اش، مرزی نبود…» — that break belongs at ۰۲ «ورود تکنسین جدید / با حساب همکار», not at the release. A reader who follows the arrows ends up at the wrong cause. Node ۰۲'s label «ورود تکنسین جدید» wraps awkwardly to 2 lines (only node that does), pushing its sub off the baseline of the others. And it is the cr-015 root skeleton verbatim — no key/lock glyph in the broken node. |
| 06 | Cost poster | **7.5** | yes (borderline) | Visually the best slide after 09: Lalezar orange on black is loud and confident, lead + impact card read cleanly. But: (a) **«حساب مشترک» is the cause, not a cost word** — compare «دوباره‌کاری», «عجله», «توقف», «ایستادن»; a single cost word like «بی‌نامی» or «بی‌صاحبی» would hit 232px and land harder. (b) With 10 visible chars the auto-fit computes ~213px and the word runs **within ~15–20px of both trim edges**, looking accidental. (c) ~270px of empty black between the orange rule and the lead/impact block. (d) Note «دسترسی مشترک = پاسخ‌گویی نامعلوم» reuses the series' «X = Y» formula yet again (deliberate motif, but it is the 4th+ time). |
| 07 | Rule | **7.5** | yes | «هر نقش، فقط کلید کار خودش را دارد.» is the best statement of the episode and the only place the key metaphor is verbalised — and there is no key drawn here. Orphan single-word line endings in three of four points («… / شود.»، «… / دارند.»، «… نه / بخش‌های داخلی لابراتوار.») make the grid look ragged. Points 3 and 4 are then repeated almost verbatim on slides 08 and 09. Large empty middle band. |
| 08 | Morvariz record | **7.0** | yes | Good, readable ledger with real timestamps (09:10–09:30) and clean role tags. But it is **redundant**: statement restates 07 pt 3–4, rows 3 and 4 restate them again, and rows 3–4 aren't events at all («ثبت ترخیص فقط برای نقش دارای مجوز کیفیت باز است» / «حساب پرتال فقط امکانات پرتال را دارد…») — they are policy sentences dressed as log lines with people as actors. Copy wraps every row to 2 lines, making the ledger heavy. No visual proof of access separation (no role/permission matrix). |
| 09 | Bench card | **8.0** | no | Save-worthy, best-composed card of the set: tilted paper, tape, checkboxes, 4 one-line items, strong title «قبل از دادن دسترسی، این چهار خط را چک کن.» Two nits: item 3 «دسترسی ترخیص و مالی از دسترسی تولید جداست» is ungrammatical («access of production»?), and item 4 repeats slide 07 point 4 again. The rotated side strip «CUT HERE · SAVE THIS CARD · CR-019» is not visible in the render (hidden behind/off the card) — dead markup. |
| 10 | Closing | **7.5** | yes | Quote is excellent and the dark spread still lands. But: **literal duplication in the next-episode block** — the renderer already prints the label «قسمت بعد» above `closing.next`, and the string itself is `'قسمت بعد: پرونده‌های تازه از اتاق پرونده'`, so the slide reads «قسمت بعد / قسمت بعد: پرونده‌های تازه از اتاق پرونده». It is also generic filler (skill: if a beat has nothing specific, cut the filler) and it's long enough to crowd the «CASE ROOM» brand block. The CTA «این را برای مدیر لابراتوار بفرست.» is flatter than the caption's version (which adds «تا قبل از فصل شلوغی…») — the slide lost its reason/moment. ~200px dead band under the quote. |

**Slides ≥ 8:** only **09** (8.0). **06, 07, 10** are 7.5 and could reach 8+ with small copy/layout fixes. **01** is 7.5 mainly because of the season-identity bug. **03 and 05** are the real weak links (6.0 / 6.5).

---

## What actually works (keep)

- «کلید کار دست کیست؟» title + «یک رمز بین سه نفر می‌چرخید. ترخیصی که روی آن حساب ثبت شد، اسم آدمش را نداشت.» hook. Concrete nouns, no adjectives, no fake stats.
- Closing quote: «رمز مشترک کار را جلو نمی‌برد؛ فقط صاحبش را پنهان می‌کند.» — quotable, true to the episode, would work as a standalone text post.
- The verdicts: «دسترسی مشترک یعنی امضای بی‌نام» (04) and «دسترسی بی‌صاحب، سابقهٔ کار را بی‌اعتبار می‌کند.» (05).
- Type/colour discipline: the zine system is intact; no screenshots, no SaaS cards, no AI-slop vocabulary anywhere in the on-slide copy.

---

## Top concrete fixes, ranked by score impact

### 1. Fix the new-season / volume identity (biggest credibility hit)
**Problem:** `compose-case-room.cjs` L892–896 defines only 3 volumes. cr-019 is index 18 → `VOLUMES[Math.floor(18/6)] = VOLUMES[3] ?? VOLUMES[0]`, so it silently inherits **Vol 1** (`دفتر اول`, `#E4491F`, identical to eps 001–006) while the data says `coverStamp: 'پروندهٔ ۰۱۹ · فصل تازه'` and `accent: '#E4491F'`.
**Fix (pick one, don't half-do it):**
- *Preferred:* add a 4th volume entry, e.g.
  `{ name: 'چهارم', color: '#2C4A8A', fg: '#FBF3E4', text: '#1E3366', onDark: '#7C9BE0' }` (a cool riso ink is the only family not used: vermilion / teal / ochre), then set `coverStamp: 'پروندهٔ ۰۱۹ · دفتر چهارم'` and `closing.next: 'دفتر چهارم · پرونده‌های تازه'`. If the accent stays warm, keep `fg` as ink `#1A1713` so small cream-on-orange text stops sitting at 3.6:1.
- *Minimum:* change `closing.next` to `'پروندهٔ ۰۲۰'` (or the actual next topic) and make the stamp and header agree on «دفتر چهارم» (or drop «فصل تازه»).

### 2. Slide 03 — replace the chat-bubble metaphor with an access log table
In `case-room-data.cjs` cr-019 `evidence`: drop `visual: 'chatrows'`. Either use `visual: 'none'` (the existing `.ev-rows` table) with account-first keys, or add a new `evidenceVisual` case `accesslog` that renders a full-width 3-column table `[حساب | چه اتفاقی افتاد | نشانه]` so the row fills the sheet edge-to-edge and kills the empty left half.
Suggested rows:
```
{ k: 'حساب پذیرش', v: 'رمز بین سه نفر دست‌به‌دست می‌شد — سابقه: هر سه نفر' }
{ k: 'تکنسین جدید', v: 'با همان حساب وارد شد — نقش شخصی: ندارد' }
{ k: 'ثبت ترخیص', v: 'روی حساب پذیرش ثبت شد — نام آدم کار: معلوم نیست' }
{ k: 'لیست قیمت', v: 'برای هر کس که وارد شد باز بود' }
```
If `chatrows` is kept, fix the label column in `case-room-zine-style.cjs`: `.chatline .t{width:110px !important;white-space:nowrap}` and shorten labels to single words («پذیرش»، «تکنسین»، «ترخیص»، «قیمت»). Keep headline «هر کار با یک حساب، به نام هیچ‌کس».

### 3. Cover — make the key read as a key and carry the motif past slide 01
In `compose-case-room.cjs` `motif.access` (L559–572):
- Move and enlarge the key out of the lock body: wrap in `<g transform="translate(40 6) rotate(20 500 440)">`, make the bow a ring `circle cx=470 cy=420 r=36 stroke-width=8`, shaft `M470 456 V540 stroke-width=9`, three teeth `M470 500 H516 M470 522 H508 M470 542 H516`. Today the bow touches the lock's right edge and the two nubs read as a magnifier/clock hand at phone size.
- Delete the stray orange dashed arc inside the lock (`M196 292 Q150 338 198 386`); it reads as a smudge/printing error.
- Fill the lock body with `#FBF5EA` (not `var(--bg)`) and add a short diagonal hatch on the lower-left corner so the body separates from the paper.
- **Carry the motif:** add a small inked key/padlock next to the rule statement on slide 07 (`rule-top` or `rule-foot`), and a faint large padlock outline as the slide-10 ghost instead of the generic «CASE ROOM» outline (or side-by-side). The copy already says «کلید» on 07; the visual should too.

### 4. Slide 06 — fix the cost word and the edge-hug
- Change `cost.word: 'حساب مشترک'` → `'بی‌نامی'` or `'بی‌صاحبی'` (a real cost, 5 chars, hits the 232px cap like «ایستادن»/«دوباره‌کاری»). Move «حساب مشترک» into the lead or note. If the two-word phrase must stay, fix `costSlide()` L800–801: `visible = [...String(c.word).replace(/\u200c/g,'')].length` ignores spaces; use `Math.floor(860 / (len * 0.50))` so the word stops at ~860px with ≥100px margins.
- Close the 270px black hole: in `.z-cost`, add `.cost-grid{margin-top:auto}` and let kicker/word/rule sit tight at top (or drop a halftone wedge there). Keep the tilted impact card — it works.

### 5. De-duplicate slides 07 / 08 / 09 (same two rules told three times)
- **08 statement** (shorter, no repeat of 07): `'در Morvariz نقش، دسترسی را تعیین می‌کند؛ نه رمزی که دست‌به‌دست می‌چرخد.'`
- **08 rows** (make rows 3–4 actual events with distinct wording + keep the tag pills):
  - row 3: `{ time:'۰۹:۲۵', who:'سیستم', text:'ترخیص فقط از حساب دارای مجوز کیفیت ثبت شد', tag:'ترخیص' }`
  - row 4: `{ time:'۰۹:۳۰', who:'کلینیک', text:'ورودش فقط به پرتال باز شد؛ بخش داخلی لابراتوار بسته ماند', tag:'پرتال' }`
- **07 points** (shorter → kills orphan words and stops repeating 08/09):
  - «کمترین دسترسی»: `'فقط بخش‌های لازم کارش را ببیند و تغییر دهد.'`
  - «تفکیک ترخیص»: `'ترخیص و تصمیم مالی هرکدام مجوز جدا دارند.'`
  - «پرتال کلینیک»: `'کاربر کلینیک فقط پرتال را ببیند، نه بخش‌های داخلی را.'`
- **09 bench items:**
  - item 2: `'نقش هر نفر با کارهای واقعی‌اش هم‌خوان است'`
  - item 3: `'ثبت ترخیص و کارهای مالی مجوز جدا از تولید دارند'`
  - item 4: `'حساب کلینیک فقط به پرتال راه دارد'`

### 6. Slide 04 — stop the ghost collision, make row 4 real
- Hide the giant ghost when it duplicates the pill tag: in `compareSlide()` render `<div class="cmp-ghost">` only if `tag.replace(/\s/g,'').length > 5`, or in CSS move it clear of the last row: `.cmp-col{padding-bottom:74px !important}` + `.cmp-ghost{bottom:-26px !important;font-size:96px !important;-webkit-text-stroke:2px rgba(26,23,19,.10) !important}`.
- Row 4: `{ label:'پرتال کلینیک', a:'وارد بخش داخلی می‌شود', b:'فقط امکانات پرتال', bad:true }` — a real failure, and it restores the full red block on the bad card.
- Row 3 wording: `a:'هر کس با رمز وارد شود'` (instead of «هر حسابی که باز باشد»).

### 7. Slide 05 — align break marker, break note and layout
At present node ۰۳ is marked broken while the note describes a role↔account gap at node ۰۲. Two coherent options:
- Mark **node ۰۲** broken: `{ n:'۰۲', label:'ورود تکنسین', sub:'با حساب همکار، بی‌نقش شخصی', broken:true }` (shortened label stays one line), make node ۰۳ normal `{ label:'ترخیص ثبت شد', sub:'به نام حساب پذیرش' }`, and set `breakNote: 'بین نقش تکنسین و حسابی که با آن وارد شد، مرزی نبود.'`
- Or keep node ۰۳ broken and change `breakNote` to `'ترخیص با حسابی ثبت شد که مال آدم کار نبود.'`
Also drop a small padlock glyph inside the broken node to bring the motif onto this slide.

### 8. Slide 10 — fix the duplicated CTA/next strings
- `closing.next`: `'قسمت بعد: پرونده‌های تازه از اتاق پرونده'` → `'دفتر چهارم · پرونده‌های تازه'` (or the actual CR-020 topic). The renderer prints the «قسمت بعد» label already; never prefix `next` with «قسمت بعد:».
- `closing.cta`: `'این را برای مدیر لابراتوار بفرست.'` → `'این را برای مدیر لابراتوار بفرست تا قبل از فصل شلوغی، نقش‌ها را یک بار مرور کند.'` (matches the caption's better CTA, gives the share a moment).
- In `.close-next b`, cap at `font-size:30px; max-width:520px` so the long next line stops sprawling under the brand block.

### 9. Slide 01 — swap boilerplate fact rows for episode content
The fact sheet currently repeats «پروندهٔ ۰۱۹ / دسترسی‌ها و نقش‌ها / دادهٔ نمایشی» already shown 3× above it. Replace rows in `coverSlide()`/fact sheet with episode-specific facts:
- ژانر → `دسترسی‌ها و نقش‌ها`
- نقش‌ها → `پذیرش · تکنسین · مدیر · کلینیک`
- سندها → `۱۰ اسلاید · ۱۰ شاهد`
- وضعیت → `سناریوی نمایشی`
And bump `.cover-hook` to `font-size:32px; font-weight:700` (or switch the strip to ink `#1A1713` on vermilion, 4.5:1) so the hook isn't borderline at phone scale.

### 10. Slide 02 — spend the orange void on episode-specific information
- Reduce the dead middle: `.scene-lead{margin-top:6px !important}` (the scene uses `justify-content:space-between`, so raising the lead compresses the gap).
- Kicker: `'شروع پرونده · صبح'` → `'شروع پرونده · سه‌شنبه صبح'`.
- Add one small cream "login slip" tape-on card next to the clock reading e.g. `حساب: پذیرش — رمز: مشترک` (3 lines, mono-ish) so slide 02 introduces the shared-account object visually and breaks the flat orange field. This is the cheapest way to raise variety without touching the whole skeleton.

---

## Notes for the next episode (series-level, not blocking 019)

- The 10-slide beat list is now fully mapped to one fixed DOM skeleton per beat. The skill asks for rotation between episodes; next volume should vary at least **two** beats structurally (e.g. evidence as a true 2-col table, root as a vertical chain instead of 4 horizontal cards, compare as stacked slips instead of two columns).
- Once «فصل تازه» becomes «دفتر چهارم», lock the four-volume palette in `VOLUMES` and document it in the brand system so the fallback to Vol 1 can never happen silently again (`?? VOLUMES[0]` should throw or warn instead).
- Cream `#FBF3E4` on vermilion `#E4491F` is 3.6:1 — fine for 100px headers, marginal for the 30px cover hook and 22px scene kicker. Prefer ink-on-accent for text below 32px on the warm volume.
