# 03 — Persian Typography System (Agent 03/20, rejection authority over Persian rendering)

Canon: 1080×1350 canvas. This report supersedes the font-role table in
`05-Audits/case-room-redesign/font-system.md` only where new evidence below contradicts it
(hamza line-height, Lalezar ZWNJ compounds). Everything else from that audit stands.
Specimens rendered fresh for this report; shipped JPGs inspected as exported files.

## Method & specimens (`docs/creative-redesign/specimens/`)

Playwright `chromium.launch({channel:'chrome'})` (pattern: `compose-case-room.cjs:875`),
RTL `<html dir=rtl>`, JPEG q92, full-page. Every weight maps to a real shipped file —
no synthetic bold, nothing downloaded, no shared file edited.

| Specimen | Evidence |
|---|---|
| `01-display-90-140.jpg` | Estedad 900/800, Lalezar 400, Vazirmatn 700 at 104–120px; Estedad 900 at 140px (clock) and 90px (hamza line); reject-proof row (Arabic ك ي + ASCII `;?`) |
| `02-body-20-32.jpg` | Shabnam 400/500/700, Estedad 400/500, Vazirmatn 400/700 at 32/28/20px, same strings |
| `03-digits-mixed-ltr.jpg` | Persian digits ۰–۹, clocks, ٪ ٫ at 96/32px; Latin codes `CR-013 A2 EX-01 17:50` isolated in RTL lines; Manrope row; mixed-digit reject row |
| `04-lineheight-hamza-zwnj.jpg` | Estedad 900 lh 1.08/1.16/1.25/1.38 and Lalezar lh 1.08/1.25 on two-line hamza copy; poster ZWNJ دوباره‌کاری at 150px (Estedad vs Lalezar); Shabnam 28px lh 1.4/1.65/1.8 |

Test strings (all faces): «تکنسین جدید، پروندهٔ قدیمی را کی دید؟» ·
«پژوهشِ تازه، چرخهٔ ژرفِ گپ‌وگفت را گشود؟» (پ ژ چ گ ک ی) ·
«رنگِ A2 که شد، رنگِ A1 ماند؛ هیچ‌کدام روی برگه نبود.» ·
«سؤالِ تأیید و رأیِ مؤسسه: مسئولِ نسخهٔ سوم کجاست؟» (ؤ ئ أ، ةٔ) ·
«می‌شود، نمی‌شود؛ هیچ‌کدام، دوباره‌کاری، همه‌چیز و پرونده‌ای کامل است.» (ZWNJ) ·
«ساعت ۱۷:۵۰، پروندهٔ ۰۱۳؛ کد CR-013 و رنگ A2 در برگهٔ EX-01 ماند.»

## License / availability inventory (searched, repo only)

- **Estedad** 400/500/700/800/900 — `00-Brand-System/fonts/estedad/*.woff2` + OFL.txt. All five true weights present and already declared in compose.
- **Shabnam** 400/500/700 — `00-Brand-System/fonts/shabnam/*.woff2` + OFL.txt.
- **Lalezar** 400 only — `00-Brand-System/fonts/lalezar/Lalezar-Regular.ttf` + OFL.txt.
- **Vazirmatn** 400/500/700, arabic+latin subsets — `frontend/public/fonts/`. **No 800/900 files exist in repo**; every Vazirmatn specimen above is true 700, labelled as such. Adding OFL 800/900 files is a main-agent decision.
- **Manrope** latin 400–800 — `frontend/public/fonts/`.
- **Peyda, Dana, IRANSansX: NOT in repo.** Searched filenames and content (`Peyda|Dana|IRANSansX`): no font files, only unrelated test fixtures named "Dana". **Documented unavailable — not downloaded, not substituted.** Any future adoption requires main-agent licensing review + adding OFL/commercial files to the repo first.

## Shipped-JPG inspection (exported files, not browser)

Inspected: cr-001-version, cr-004-shade, cr-013-newtech, cr-018-finale — covers (01)
all four; scene (02) all four; cr-001/03, cr-013/05, cr-001/06, cr-018/06, cr-013/09,
cr-018/09, cr-004/10. Verdicts:

- **REJECT — hamza collision, cr-013 cover (01):** at cover lh 1.16 the ةٔ hamza of line-2 «پروندهٔ» sits directly under the ی-dots of line-1 «تکنسین», reading as a stray floating mark between lines. Same defect milder on cr-001 cover (نسخهٔ) and cr-013/05 root statement («تاریخچهٔ»), cr-018/09 bench title («پروندهٔ»). Fix rule: hamza-bearing display lines lh ≥1.25 (specimen 04: 1.16 still ambiguous, 1.25 separates; even 1.38 cannot close Estedad's hamza-to-base gap — see per-face findings).
- **REJECT — Lalezar ZWNJ poster, cr-001/06:** «دوباره‌کاری» at 236px breaks into three visual islands; the ZWNJ gap is wider than a space. cr-018/06 «ایستادن» (no ZWNJ) is fine. Rule below restricts Lalezar accordingly.
- **PASS shaping:** گ (رنگ، گشود), پ dots (پرونده، بپرسد), چ three-dot hook (هیچ‌کس، چک، تاریخچه), ژ (ژرف specimen), ک/ی Persian forms, ،؛؟ placement (cr-004/02 «مرجع؟» «همان…», cr-001/02 ؛) all correct in exported JPGs. No letter is clipped at slide edges in inspected slides; no word is hyphenated or split across lines.
- **PASS bidi:** Latin codes `A2/A1/CR-013/EX-01` never reorder inside Persian lines (cr-004/01 reads رنگ A2 که… شد A1 correctly RTL-first; cr-001/03 «لبهٔ گرد — رنگ A1» token intact). Persian clocks ۱۷:۵۰ / ۰۹:۰۰ read correctly; note Estedad Persian **۹ descends below baseline** (cr-013/02, cr-018/02) — needs clear space below scene-time, never flush to a rule.
- **Watch:** Shabnam body hamza (لبۀ cr-004/02, تأیید cr-004/10 CTA, شناسۀ cr-018/09) is legible at 24–30px but small; at the 17px footer floor it must be rechecked per slide (§Acceptance).
- ZWNJ in Shabnam/Estedad body is correct everywhere inspected (می‌شود، هیچ‌کدام، نمی‌کند، پرونده‌ای، همه‌چیز). No Arabic ك/ي or ASCII punctuation found in fa copy of inspected slides.
- Codepoint scan of `case-room-data.cjs`: Persian digits, ZWNJ and Persian ك/ی dominate fa strings; Arabic ك/ي and Arabic-Indic digits (٠١٢…) occur in `ar:` locale fields, where they are correct — do not "fix" those.

## Glyph findings per face

### Estedad 900/800 — FINAL display face (with hamza caveat)
- Heaviest true poster cut in repo; dots and counters survive best at small sizes (specimen 01/02). گ، ژ، چ، پ clean at 20–140px.
- **Hamza floats high and detached** on ةٔ (پروندهٔ، نسخهٔ), ؤ (سؤال، مسئول), ئ (تأیید، رأی): the mark sits well above its base letter, worst on ةٔ (specimen 01, 04). Line-height separates lines but cannot reattach the mark — single-line hamza words still show the gap. Mitigate: lh ≥1.25 on multi-line hamza display; proof every ةٔ word at 100% (checklist item 2). Do not fake-fix with letter-spacing (breaks joining) or by inserting spaces.
- Final ی dots at 900 smear toward a blob (کی in specimen 01); acceptable at display where word shape carries reading, **forbidden as body face at 900**.
- Persian digits poster-strong (specimen 01/03); ۹ descender and ۷'s open V are the face's digits — budget space below ۹.
- Wider advance than Lalezar ≈8%: wraps earlier — every FINAL size below already budgets for it. Orphan control: unbroken single word (را، کی) must never be left alone at a line end/start (specimen 01 shows all faces orphaning را at 104px on that sentence — integration must re-break lines, §Acceptance 5).

### Shabnam 400/500/700 — FINAL body face (unchanged)
- Best body texture; ZWNJ gap narrow and correct at 20–32px (specimen 02); چ/پ/ژ dots crisp at 20px; Latin digits/codes designed in-file (A2 inside Shabnam text, specimen 02/03) — no fallback surprises.
- Hamza smaller and closer to base than Estedad's at body sizes, but تأیید/لبۀ idiom still needs the 100% proof at ≤24px. Diacritics (harakat) render but clutter — production copy carries none except ةٔ ezafe; keep it that way.
- Multi-line body needs lh ≥1.65: at 1.4 ascenders/dots of adjacent lines touch (specimen 04). Weakest face at 16px — footer floor 17px stands.

### Lalezar 400 — restricted poster/ghost only (tightened)
- Tightest, most harmonious ؤ/ةٔ hamza of all faces (specimen 01/04) — its one shaping superiority.
- **ZWNJ gap too wide at every size tested** (specimen 01 گپ‌وگفت, 04 دوباره‌کاری at 150px, cr-001/06 at 236px): compounds split visually. **ZWNJ-bearing words are now forbidden in Lalezar** (see FINAL).
- Single weight; dots merge below ~44px; narrow advance fits ~8% more per line. Latin is a condensed poster cut — masthead/decoration only, never data.

### Vazirmatn 400/500/700 — fallback only, not a voice
- Cleanest neutral joins; correct at 20–32px (specimen 02); mixed RTL/LTR correct **only when the latin subset @font-face is declared** (specimen 03) — compose currently declares arabic subsets only, so Vazirmatn Latin digits would fall back to a system font. Moot under FINAL (Manrope carries Latin), but recorded as a blocker if Vazirmatn is ever used for codes.
- At equal px it reads as emphasized UI text, not a poster cut; 800/900 do not exist in repo (above). Hamza floats like Estedad's. Use only if product-continuity fallback is ever invoked by main agent.

### Manrope 600/700/800 — FINAL Latin face
- Covers every Latin need: masthead, codes, Latin clocks in log artifacts, rails (specimen 03). Direction-isolated tokens render `17:50` unflipped inside RTL lines.

## FINAL system (1080×1350) — freeze for integration

**Voices: Display/editorial = Estedad · Body = Shabnam · Latin = Manrope · Numeric = Persian digits in the host voice (Estedad for poster clocks, Shabnam in prose), Latin digits only in Manrope codes · Lalezar = single-word poster/ghost ≥120px only.**

| Role | FINAL family / weight | Size / line-height | Tracking |
|---|---|---|---|
| Masthead `CASE ROOM × MORVARIZ` | Manrope 800 | 26px / 1.2, ltr-isolate | .08em (Latin only) |
| Cover title (display) | Estedad **900** | **124px / 1.16**; **1.25 if line contains ؤ ئ أ or ةٔ** | 0 |
| Cover hook band (editorial-body) | Shabnam 500 | 30px / 1.75 | 0 |
| Scene time `۱۷:۵۰` (numeric poster) | Estedad **900**, Persian digits | 180px / 0.95, clear space below (۹ descender); **verify overflow at integration** (rendered here at 140px) | 0 |
| Scene lead | Shabnam 400 | 30px / 1.8 | 0 |
| Q-strip lines | Shabnam 500 (who-label Shabnam 700 21px) | 28px / 1.65 | 0 |
| Evidence title (editorial) | Estedad **900** | 54px / 1.25 (1.3 if hamza) | 0 |
| Evidence body rows | Shabnam 400 | 24px / 1.65 | 0 |
| Root statement (editorial) | Estedad **800** | 60px / 1.38 | 0 |
| Root verdict | Estedad **800** | 56px / 1.3 | 0 |
| Build-node label | Estedad **800** | 36px / 1.25 (1.3 if hamza) | 0 |
| Build-node sub / compare rows | Shabnam 400 | 22px / 1.55–1.65 | 0 |
| Cost word (poster, single word, **no ZWNJ**) | Lalezar 400 | 236px / 1.0 | 0 |
| Cost lead / impacts | Shabnam 400 / 500 | 31px / 1.85 · 25px / 1.6 | 0 |
| Rule statement (display) | Estedad **900** | 92px / 1.22 (1.28 if hamza) | 0 |
| Rule points | Estedad **800** 42px / 1.28; detail Shabnam 400 23px / 1.65; numeral Manrope 800 34px | as stated | 0 (Latin numeral .08em allowed) |
| Morvariz statement (editorial) | Estedad **800** | 56px / 1.42 | 0 |
| Morvariz ledger rows | Shabnam 400 (time/who/pill Shabnam 700) | 24px / 1.55–1.65 | 0 |
| Bench card title (display) | Estedad **900** | 58px / 1.28 (1.3 if hamza) | 0 |
| Bench card items (body) | Shabnam 500 | 28px / 1.65 | 0 |
| Bench foot / side rail | Shabnam 500 19px · rail Manrope 800 Latin | 19px / 1.5 · rail 16px ls .14em | rail Latin-only .14em |
| Closing quote (display) | Estedad **900** | 84px / 1.28 (1.32 if hamza) | 0 |
| Closing CTA (body) | Shabnam 400 | 28px / 1.75 | 0 |
| Next-episode line | Estedad **800** | 36px / 1.3 | 0 |
| Kicker / eyebrow (label) | Shabnam **700** | 22px / 1.4 (cover eyebrow 24px) | 0 |
| Stamps / pills (label) | Shabnam **700** | 19–20px / 1.4 | 0 |
| Footer `rail-bottom` | Shabnam 400 17px / 1.5; page no. Shabnam 700 **19px Persian digits**; Latin `CR-001 · CASE ROOM` Manrope 700 15px ls .06em ltr-isolate | as stated | Persian 0; Latin .06em |
| Chat/evidence micro-copy | Shabnam 400/700 | ≥19px, lh ≥1.55 | 0 |
| Ghost words (decorative) | Lalezar 400 | 150–340px | 0; never informational |

Tracking law: **`letter-spacing: 0` on every Persian/Arabic-script string, always** — any positive tracking breaks cursive joining. Tracking is legal only on Latin-only strings (masthead .08em, codes .06em, rail .14em) and must never leak into a Persian run via inheritance.

Line-height law: display hamza-free 1.15–1.22 · **display with ؤ ئ أ / ةٔ ≥1.25** (this report raises the previous audit's 1.18 — specimen 04 + cr-013/01 prove 1.16–1.18 still collides) · multi-line statements 1.35–1.45 · body 1.65–1.85 · single-line footer 1.5 · poster clock 0.95–1.0 (no wrap).

## Digit rules (freeze)
1. Persian digits (۰۱۲۳۴۵۶۷۸۹, U+06F0–06F9) in Persian prose: hours, dates, counts, prices, page numbers (`۱۷:۵۰`, `۱۴۰۳`, `۱۰ / ۱`). Arabic-Indic digits (٠١٢…, U+0660–0669) only in `ar:` locale copy.
2. Latin digits only for copy-paste identifiers: `CR-001`, `EX-01`, shade codes `A1/A2/B1`, `V3`, masthead, and timestamps quoted as system/log artifacts — always `direction:ltr; unicode-bidi:isolate`.
3. Never mix systems inside one number: `17:۵۰` / `۱۷:50` are both rejected (specimen 03, bottom row). Pick per string by rules 1–2.
4. `٪` (U+066A) with Persian digits in prose; `%` only inside Latin/code strings. Decimal separator in Persian prose is `٫` (U+066B), e.g. `۳٫۵` — never `3.5` inside a Persian sentence.
5. Poster clocks are Persian digits in Estedad 900 (۱۷:۵۰); the colon is U+003A inside the Persian digit run — no bidi isolate needed, but the ۹ descender needs clear space below.

## Punctuation / ZWNJ / codepoint rules (freeze)
- Persian letters only: ک U+06A9 · ی U+06CC · گ U+06AF · پ U+067E · چ U+0686 · ژ U+0698. Reject Arabic ك U+0643 / ي U+064A in fa copy (specimen 01 reject row — forms visibly differ).
- Punctuation: ، U+060C · ؛ U+061B · ؟ U+061F · «» U+00AB/00BB. Reject ASCII `, ; ?` in Persian runs. ؟/؛ attach to preceding word with no inserted space; ، likewise.
- ZWNJ is U+200C, never a space, never removed: می‌شود، نمی‌شود، هیچ‌کدام، دوباره‌کاری، همه‌چیز، پرونده‌ای، جابه‌جایی، گفت‌وگو. A space-substituted compound is a reject. No kashida/tatweel (ـ) anywhere. No vocalisation diacritics (fatha/kasra/damma) in production display or body copy — specimen test strings carried them only to prove clutter; ةٔ ezafe hamza is the sole permitted mark.
- Mixed lines: wrap every Latin token (`CR-013`, `A2`, `17:50`) in its own ltr-isolated span; never let RTL reorder a code or clock. Persian text before/after the span keeps normal RTL flow (specimen 03).
- No synthetic bold: weights only from shipped files (Estedad 800≠900≠700 are distinct faces). Vazirmatn 600–700 requests must not synthesize — and under FINAL, Vazirmatn carries no slide role.

## Acceptance checklist for integration (any FAIL = reject, return to integration)

1. Font files resolve from repo paths only; Peyda/Dana/IRANSansX absent from every `@font-face`; Vazirmatn latin-subset declared **iff** Vazirmatn is introduced for Latin (not in FINAL).
2. Every display line containing ؤ ئ أ or ةٔ proofed at 100% in the **exported JPG**: hamza must not touch or visually attach to the line above; lh ≥1.25 verified in CSS.
3. No ZWNJ compound set in Lalezar; cost word is a single ZWNJ-free word; ZWNJ = U+200C in data (codepoint grep, fa fields only).
4. Codepoint grep (fa fields): zero ك/ي, zero ASCII `,;?` inside Persian strings, zero Arabic-Indic digits; Persian punctuation counts > 0 where copy requires them.
5. No orphan single word at line end/start in any display/editorial block (را، کی، شد…); re-break lines before shrinking type. Cover title alone readable at 200px wide thumbnail.
6. Digit audit per string: prose Persian, codes Latin+isolated, no mixed-system number; poster clock overflow-checked (compose check) and ۹-descender clear of rules below.
7. `letter-spacing:0` on all Persian runs (computed style), tracking only on the three Latin exceptions listed.
8. Body lh ≥1.65 multi-line; footer ≥17px Shabnam; nothing informational below 19px; Shabnam hamza words (تأیید، لبۀ) proofed at 100% at their final size.
9. Final full-set JPG contact-sheet review at 100% — browser-only approval is not acceptance.

## Honest limits
Scene-time 180px is extrapolated from the 140px render in specimen 01 (Estedad 900 digits at 180px ≈660px wide, inside the 1000px content box) — integration must confirm with the compose overflow check before freezing. Vazirmatn 800/900 could not be tested (files absent). Specimen furniture/labels are not slide copy. Prior audit specimens (`05-Audits/…/specimens-font/`) remain valid supporting evidence and are not duplicated here.
