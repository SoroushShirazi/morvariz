# CASE ROOM QA — anti-slop, Instagram mechanics, upload-pack audit (18 posts / 180 slides)

Agent 20/20. Read-only audit. No draft, renderer, or scanner file was edited.

## Method and evidence actually run

- Read `anti-slop-playbook.md` (incl. §5b, the 22 OscarC178-style feed signals), `instagram-reach-playbook.md`, `slop-audit.mjs`, and `export-upload-packs.cjs`.
- Visually inspected all 18 covers (`03-Processed-Assets/posts/fa/case-room/cr-001…018/01.jpg`).
- Read all 18 draft JSONs in `tools/social-studio/content/drafts/*case-room*.json` (fa/en/ar/de captions, hashtags, assets, disclaimers, `scheduledAt`, state).
- Ran, read-only:
  - `slop-audit.mjs` on all 18 drafts → **18/18 PASS, zero findings** (exit 0, 8 sections each).
  - `validate.mjs --file … --json` on all 18 drafts → **18/18 OK**, 0 block / 0 warn. All drafts are `state: drafted` (not yet approved — see §5).
  - Node counts over the 18×10 slide files in processed assets → **180/180 present**, each episode exactly `01.jpg…10.jpg`.
  - Cross-checked `case-room-data.cjs` `scheduledAt` against every draft: identical, 3-hour steps from `2026-12-27T18:00+03:30` to `2026-12-29T21:00+03:30` (17 gaps × 3h, no gap/overlap).
- Disclosure: a `--help` probe of the exporter actually executed it (the script has no `--help` guard — see §5, gap E1). It raced the main agent's parallel export; the `cr-006-delivery` pack is currently incomplete as a result. This is reported as a finding, not hidden.

## Bottom line

No banned-vocabulary slop anywhere: no hype words, no emoji, no exclamation stacks, no hashtag walls, no em-dash chains. The deterministic gates are honestly green.

The real risk is **series-level template uniformity that a per-file scanner cannot see**: 16 of 18 fa captions end with the same save-the-bench-card sentence, all 18 contain a `در Morvariz …` paragraph, 17 of 18 share one 4-paragraph skeleton, and the consequence paragraph is a rule-of-three in most episodes. That is the OscarC178 "rhythm/formatting" family at corpus level, not word level. One factual error must be fixed before upload (018 says "ten dossiers" for an 18-episode series), one pack is incomplete (006), and the exporter drops the synthetic-demo disclaimer from pasted captions (§5).

---

## 1. Captions vs the 22 feed signals — per-episode verdicts

Signal shorthand: **R3** rule-of-three, **STAG** staging/antithesis ("not X but Y" family), **RUNUP** staged run-up / reveal ("the right move is…"), **BAIT** engagement-bait repetition, **FAKE** fake specificity (unlabeled invented scene detail), **SUM** summary wrapper, **BRO** broetry/staccato fragments.

| Ep | Verdict | Exact phrases still reading AI (fa primary; en/ar/de inherit) |
|---|---|---|
| 001 version | WATCH | R3: «نتیجه‌اش دوباره‌کاری است: نوبت بیمار عقب می‌افتد، تکنسین دوباره روی همان کار وقت می‌گذارد و اعتماد بین کلینیک و لابراتوار ترک می‌خورد» (three balanced consequences). RUNUP: «راه‌حل پیچیده نیست:» (surprisingly-simple staging). STAG×3: «هیچ‌کس دروغ نمی‌گوید» + en "Nobody is lying… nobody owns" + "Three memories hold three pieces" (triplet). BAIT: double action (save + send) — playbook sanctions one. Only 5-paragraph caption; the extra paragraph is the send-action. |
| 002 impression | WATCH | Parallel if/then staging: «اگر کار همین امروز شروع شود، نقص بعد از ساخت کشف می‌شود… اگر سؤال قبل از شروع ثبت شود، شاید همان روز جواب برسد» (en mirrors). Aphorism: en "hurry does not replace an answer". R3 consequence list in both branches. |
| 003 urgent | FIX (de) / WATCH (fa) | STAG (semicolon antithesis the fa scanner misses): «عجله فقط تاریخ را جلو انداخت؛ وضوح بود که کار را جلو برد» / en "Hurry only moved the deadline; clarity is what moved the job". de register break: formal «Bevor **Sie**… holen **Sie**…» then «**Speichern Sie** die Werkbankkarte **der letzten Slide**» — Sie/du mix **and** a gender error (`der letzten Slide`). Colon list of four intake answers is legitimate domain content, keep. |
| 004 shade | WATCH | R3: «نتیجه می‌شود اختلاف رنگ، پرداخت دوباره و بحث «من گفتم، تو گفتی»». RUNUP reveal «نتیجه می‌شود». en soft staging "each person carries a different picture in their head". |
| 005 release | WATCH | STAG: «هشدار پنهان از واقعیت پاک نمی‌شود؛ فقط به مرحلهٔ بعد منتقل می‌شود». RUNUP: «تصمیم درست این است که ترخیص با هشدار ثبت شود، دلیلش روی پرونده بماند و نام تصمیم‌گیرنده معلوم باشد» (triplet after staging). de has that episode's only em dash (1 — within limit, noted for completeness). |
| 006 delivery | WATCH | STAG: «هیچ‌کدام دروغ نمی‌گویند. مشکل این است که از آن بسته فقط یک جمله مانده» — «مشکل این است که» is the profound-staging shape; scanner has «مسئلهٔ اصلی این است» but not «مشکل این است که» (§2). The 5-stage lifecycle list (draft→delivered→returned/failed) is real domain sequence, not R3 slop — keep. |
| 007 invoice | PASS (cleanest of the 18) | Only a mild colon teaser «در نگاه اول همه‌چیز درست است:». The estimate-vs-definite-balance hedge («برآورد است» مرز معلوم) is the playbook's honest-uncertainty pattern, not slop. Use as the internal reference tone. |
| 008 stock | FIX (series claim) | Closing series claim is wrong-framed: «این هشت پرونده یک روز کامل اتاق پرونده بود» — Dec 28 carried 6 posts (003–008); eight is the cumulative count, not one day. R3 rhetorical question: «برای کدام پرونده، از کدام لات و تا چه زمانی». STAG bait-repetition as usual. |
| 009 equipment | WATCH | STAG: «فقط یک ماشین از کار نمی‌افتد؛ صف کارهای پشت آن هم روی زمین می‌ماند» + «توقف به یک بحران تلفنی تبدیل می‌شود» (metaphor staging). Otherwise concrete (calibration error, label in the room) — specifics carry it. |
| 010 price | WATCH | Aphorism staging: «هر ردیف فاکتور به یک مذاکره تبدیل می‌شود». Requirement triplet (base price / material+rush approval / invoice mirrors lines). de "wird jede Rechnungszeile zur Verhandlung" calques the aphorism — stiffness, not error. |
| 011 rework | WATCH | STAG: «از گزارش حذف می‌شود اما از جیب لابراتوار و وقت تکنسین می‌رود» + intensifier «واقعاً گران است». en "it leaves the report but still leaves the lab's pocket" — double-leaves is a tell of templated antithesis. |
| 012 count | WATCH | STAG: «اختلاف انبار لزوماً نشانهٔ گم‌شدن نیست؛ خیلی وقت‌ها مصرفی است که ثبت نشده» + neither/nor stack «نه هزینهٔ واقعی کار معلوم است و نه می‌فهمی…». 4-item chain list in the Morvariz paragraph is near-template (see §4). |
| 013 newtech | WATCH (generic) | Balanced binary: «دانش لابراتوار به حافظهٔ آدم‌ها گره می‌خورد؛ با رفتن یا جابه‌جا شدن یک نفر، کار می‌ایستد یا اشتباه قبلی تکرار می‌شود». Fails C3 stranger test hardest of the 18 — any case software could paste this caption; only the scene (half-finished case on the bench) is Morvariz-specific. |
| 014 status | WATCH | FAKE: «امروز هم همین اتفاق افتاد و دکتر گفت دیروز هم همین را شنیده» presents a synthetic scene as a real "today" anecdote; the caption text itself never labels it demo (draft `disclaimers` carry it, exporter drops it — §5). STAG: «مشکل بی‌ادبی نیست؛ وضعیت کار در یک جای قابل خواندن نبوده». |
| 015 shift | WATCH | Textbook missed STAG: «تحویل شیفت یعنی تحویل کارهای ناتمام، نه خداحافظی» = "X means X, not Y" — scanner's fa pattern requires «نه فقط…بلکه» so this sails through. R3 motif repeated: «سه کار نیمه‌کاره… سه علامت سؤال». |
| 016 signature | WATCH | STAG×2: «هیچ‌کس دروغ نمی‌گوید؛ ولی امضایی که به نسخه و زمان وصل نیست، تأیید نیست» and definition-triplet «تأیید یعنی معلوم باشد چه کسی، چه زمانی و کدام نسخه را تأیید کرده است». The who/when/which triplet is a real approval rule — borderline keep, but it reads staged. |
| 017 files | PASS-WITH-NOTES | Triple-parallel opening («عکس رنگ در گالری گوشی… اسکن در پیام… فرم در لپ‌تاپ…» / "three files through three channels") is R3-shaped but every item is a concrete place, so specificity beats the tell. Strongest caption craft along with 007. |
| 018 finale | **FIX (factual)** | **Wrong count in all four locales**: «این ده پرونده یک مجموعهٔ کامل از همان ایده بود» / "these ten dossiers" — the series is 18 episodes. Leftover from a 10-episode plan. Plus 4× parallel «بخشی در…، بخشی در…» stack and a SUM wrapper (legitimate for a finale, but fix the count first). |

Cross-locale notes (en/ar/de are faithful translations; these are the exceptions):

- **de register**: 001/002/005–018 use du-imperatives ("Wisch durch und speichere"); 003 and 004 switch to Sie-forms mid-series, and 004 mixes both in one caption ("Schließen Sie die Referenz sauber… Wisch durch und speichere"). One register must win before upload.
- **de 003 grammar**: «der letzten Slide» — pick «Folie»; also capitalisation «der letzten Slide» vs «am Ende» elsewhere.
- **ar**: no banned shapes found beyond inherited ones. Loanword «الاسكان» (002/017) vs «المسح» would be cleaner Arabic, but it is consistent; flag only.
- **en fragments (BRO, mild)**: 001 "Tuesday, 16:42." and 002's short scene sentences lean on fragment rhythm; under the scanner's staccato threshold (≥4 sentences ≤4 words) and readable as scene-setting — watch, don't rewrite.
- **Hashtags**: exactly 3 per locale in all 18 (house style met, no stacks). en repeats `#Morvariz #CaseRoom #DentalLab` in 14+ episodes — consistent series identity, weak per-episode discoverability. Acceptable trade-off; do not "fix" by adding tags.
- **Punctuation**: fa captions have zero em dashes and zero exclamations across all 18 (verified by count). en likewise. The playbook's punctuation sells are clean.

### Corpus-level signals the per-file scanner structurally cannot see

- `کارت میز آخر را ذخیره کن` — **16/18 fa captions** (en "save the bench card" 17/18, counting 018's series variant). Identical CTA every 3 hours × 18 posts = banner blindness; by episode 010+ readers will pattern-skip it.
- `در Morvariz` — **18/18**. The brand paragraph is always paragraph 3, always "in Morvariz X stays on the same case". True every time; templated every time.
- Skeleton: scene → consequence-triplet → Morvariz paragraph → save-CTA in 17/18 (001 adds the send sentence).
- `هیچ‌کس دروغ نمی‌گوید` family in 001, 006, 014 (fa), 016 — four episodes open their diagnosis with the same absolution. One is voice; four is a tic.

## 2. `slop-audit.mjs` coverage gaps — concrete new patterns

Current coverage is lexical (banned words/phrases) plus rhythm heuristics (staccato ≥4, broetry ≥72% short lines, repeated opener ≥3). Everything below passed it clean and should warn/error. Patterns are drop-in `WORD_PATTERNS`-style regexes unless noted.

1. **Fa semicolon antithesis** (missed in 003, 005, 009, 012, 014, 015): the scanner only catches «نه فقط…بلکه». Add:
   `/(?:[^.!؟\n]{0,60}؛\s*(?:فقط|تنها|در واقع|همین|نه\s))/gu` → `SLOP_FA_ANTITHESIS`, plus the explicit shapes `/(?:یعنی[^.!؟\n]{0,50}،\s*نه\s)/gu` (015) and `/(?:مشکل این است که|سؤال اینجاست|جواب ساده است)/gu` → `SLOP_FA_PROFOUND` extensions (006, 014).
2. **En "only X; Y is what…" antithesis**: `/\bonly\b[^.!?]{0,45};[^.!?]{0,45}\bis what\b/gi` (003 en).
3. **Ar equivalents**: `/المشكلة أن/gu` and semicolon-antithesis mirror `/(?:؛\s*(?:فقط|إنما|بل))/gu` → `SLOP_AR_ANTITHESIS` (Arabic currently has only 3 patterns vs fa's 13).
4. **De register consistency** (not regex-listable as banned words): if text contains `\bSie\b` and a du-imperative (`Wisch|Schick|speichere|du\b`), warn `SLOP_DE_REGISTER_MIX`. Add fixed check `/der\s+\w+en\s+Slide\b/` → `SLOP_DE_GENDER` (003).
5. **Rule-of-three detector**: per sentence, count comma-clauses ending in «و»/«and»/«und» before terminal punctuation; ≥2 sentences with exactly-3-part comma+and shape in one caption → warn `RHYTHM_TRIPLET`. Would have flagged 001, 004, 015, 016, 017 openings. (Domain sequences like 006's lifecycle or 003's intake list need a human allowlist — warn, don't error.)
6. **Corpus mode (biggest gap)**: `--corpus <glob>` that counts sentence-level n-grams across files; any sentence (≥6 words) present in ≥8 files → warn `CORPUS_TEMPLATE` with the count. Would report `كارت میز آخر را ذخیره کن` 16/18 and `در Morvariz…` 18/18. Per-file runs can never see this class.
7. **Count-consistency check**: fa/en number-words (`ده|هشت|ten|eight`) in series-position sentences vs declared series size in the draft metadata → error `SERIES_COUNT_MISMATCH` (018, 008). Needs the expected count passed in; trivial to add.
8. **Disclaimer-presence check**: if `disclaimers[locale]` exists but caption text contains none of `نمایشی|ساختگی|synthetic|demo` → warn `DISCLAIMER_NOT_IN_CAPTION` (all 18 captions rely on slides' footer; see §5 for the exporter side).
9. **CTA-count check**: captions with two imperative actions (ذخیره کن + بفرست / save + send) → warn `DOUBLE_CTA` (001, 018). Playbook asks for one natural action.

Severity guidance: 1–4 and 6 as `warn` (editorial), 7 as `error`. Do not promote R3 to error — 006/017 show triplets that are real content.

## 3. Covers ranked by thumbnail hook strength

All 18 covers share one anatomy: huge Lalezar title top-right, colour strip with one-line tension, **~40% empty middle**, dossier card bottom-left, motif bottom-right, series header/footer. At thumbnail size the title and strip survive; the dossier card (`۱۰ اسلاید · ۱۰ شاهد` metadata) and the motif are illegible noise, and the black episode pill at the very bottom edge is **clipped in the renders** (seen on all Volume 1 covers inspected at full size). Ranking below is by title specificity + motif legibility at small size, not by layout (layout is constant).

Strongest → weakest:

1. **003 سفارش ۱۷:۵۰** — time-stamp is instantly specific; clock motif is the most legible of the set at small size.
2. **004 رنگ A2 که A1 شد** — two concrete shade codes; shade-guide motif reads even tiny.
3. **014 کلینیک زنگ می‌زند: کارم کجاست؟** — direct speech every lab worker has heard; question mark does the hook work alone.
4. **001 نسخهٔ سوم را کی دید؟** — question + stacked-papers/v3 motif; slightly abstract ("third version" needs the strip to land).
5. **009 دستگاهی که خوابید** — vivid human verb for a machine; motif is a weak generic device outline, title carries it.
6. **017 فایلی که فقط در گوشی توست** — universally recognisable situation; phone motif small but the strip explains.
7. **006 تحویل بی‌امضا** — two-word tension, box motif generic.
8. **007 فاکتور بی‌شاهد** — same «بیـ…» construction as 006 back-to-back (007 follows 006); pair reads cheaper together.
9. **002 قالب برگشتی** — «برگشتی» is ambiguous (returned tray? sent back?); arch motif is the best-drawn after 003's clock but the title undersells it.
10. **005 ترخیص با یک هشدار** — clear stakes, warning-triangle motif legible; "release with a warning" needs domain context a cold viewer lacks.
11. **010 قیمت را بعد از کار گفتیم** — honest confession hook, but long (5 words) and the price-tag motif is faint.
12. **011 دوباره‌کاری که شمرده نشد** — long relative clause; loop motif generic. Money angle (strip) is stronger than the title.
13. **013 تکنسین جدید، پروندهٔ قدیمی** — two nouns and a comma; no tension verb. Ochre volume opener deserves a sharper title than the volume's weakest.
14. **016 امضای پایین فرم** — descriptive, not conflictual; form motif generic.
15. **015 تحویل شیفت** — a topic label, not a hook; clock motif repeats 003's device. The strip («سه کار… از یاد رفت») is the actual hook and it is small.
16. **012 انبار گردی آخر ماه** — names an activity, promises nothing; clipboard-talies motif is the least distinctive in the set.
17. **018 پرونده‌ای که فردا هم هست** — abstract finale line; acceptable as a finale for existing followers, near-zero cold hook. Ranked low on hook strength specifically, not on fitness as a closing cover.

Systemic cover notes (apply before any re-render decision):

- The empty middle third is the largest wasted hook surface in the set. Moving the motif up beside the strip, or enlarging it, would help every episode without touching typography.
- Title shapes repeat: relative-clause «که…» titles in 004, 009, 011, 017, 018; «بیـ…» titles in 006, 007. In a 3-hour cadence feed these blur together.
- The bottom black pill clipping should be checked in the renderer — if it is in the export, it is in every post.

## 4. Carousel completion risks

Slide 2 is the `scene` beat in every episode (time/place + lead + three dialogue lines, third line as punchline). Assessed from `case-room-data.cjs` scene text:

**Strong slide 2s** (immediate payoff, new information beyond the cover):
- **001** — three-way version split (voice note / bench slip / production queue) in the lead itself.
- **003** — «همان قبلی دیگر…» lands the intake failure in one line.
- **014** — «دیروز هم همین را گفتید» (third line) is the best second-slide beat in the series: grievance + repetition in five words.
- **017** — «کدام‌شان مال نسخهٔ آخر است؟» poses the exact question the carousel must answer.

**Weak slide 2s** (restate cover, spoil the reveal, or delay tension):
- **012** — lead opens with "numbers match the system" (anti-climax); the real question only arrives in line 2 dialogue. Highest swipe-away risk in the set.
- **002** — lead states both branches («اگر امروز شروع شود فردا دیر است؛ اگر امروز بپرسد شاید امروز حل شود») and pre-answers slides 3–5; evidence slide has nothing left to prove.
- **005** — dialogue argues the correct position («نه. بنویس چرا باقی است…») on slide 2; root-cause/comparison slides become redundant.
- **008** — third line «کجا نوشته شده؟ هیچ‌جا.» is a rhetorical Q-reveal (scanner's QA shape in spirit); playful once, but it is the same trick as 011/015.
- **013** — lead restates the cover premise (previous tech gone, case half-finished) with no new tension; cold open reads as recap.
- **015** — «همه‌شان تقریباً یک وضعیت دارند» repeats the cover strip's claim; "three question marks" beat is used in both caption and scene.

**Repeated beats across the 18 (completion-fatigue risk at 3h cadence):**

- Every slide 7 is "rule" with exactly 4 numbered items; every slide 9 bench card is exactly 4 items; every slide 10 is quote + CTA + next-episode teaser. By episode 011 a returning viewer can recite the skeleton — saves may hold (bench cards are the save asset) but completion will decay.
- Third dialogue line as punchline in 15+ scenes; clocks as motif/time-device in 003 and 015 back-to-back within two volumes.
- Volume transitions are the soft spots: 006→007 (delivery→invoice, both «بیـ…» covers), 012→013 (volume 3 opener has the weakest title of its volume), 017→018 (finale cover abstract).

Mitigation without re-rendering: none available post-hoc except cover-order at upload (do not reorder — schedule is fixed); flag 012, 015, 016, 013 covers above as the episodes to watch in completion telemetry first, per the reach playbook's "compare covers within a pillar" rule.

## 5. Upload-pack completeness (exporter audit)

Exporter inspected: `Morvariz-Content-Studio/00-Brand-System/templates/export-upload-packs.cjs` (68 lines, mid-edit during this audit — draft-matching block changed between reads). Current generated packs inspected on disk.

**Per pack (intended):** `01.jpg…10.jpg`, `caption-fa.txt`, `caption-en.txt`, `caption-ar.txt`, `caption-de.txt`, `alt-texts.txt`, `info.txt`.

### Passes

- [x] Slide order: source files filtered `/^\d{2}\.jpg$/`, sorted, count asserted `!==10` throws **before** writing. Pack filenames preserve order.
- [x] Slide inventory: processed assets contain exactly 180 files, 10 per episode (verified).
- [x] Caption paste format: `text.trim()` + `\n\n` + hashtags joined by space + trailing newline, UTF-8, one file per locale. Sample `cr-001-version/caption-fa.txt` inspected — paste-ready, exactly 3 hashtags.
- [x] Hashtags: 3 per locale in all 18 drafts; exporter appends rather than embedding (no hashtag-in-body duplication).
- [x] Alt texts present: every draft asset has `altText` (lengths 44–238 chars; slide 2 longest, slide 7/9 shortest). `alt-texts.txt` numbers them `01.jpg — …` matching slide order (spot-verified asset suffix order `-01…-10` on 001).
- [x] Schedule slots: `info.txt` prints `ep.scheduledAt`; data and drafts agree on all 18, 3-hour steps, 18:00 Dec 27 → 21:00 Dec 29 (+03:30).
- [x] Locale completeness: all four caption files written for every pack inspected.

### Blockers / gaps

- **B1 — `cr-006-delivery` pack is incomplete**: currently contains only `07.jpg…10.jpg` + text files (slides 01–06 missing). Cause: concurrent exporter runs (my `--help` probe + main agent). Fix: freeze exporter, delete pack, re-run `--only=cr-006-delivery`, verify 10 slides before scheduling 006. Do not hand-copy.
- **B2 — Synthetic-demo disclaimer is dropped**: every draft carries `disclaimers[locale]` («این کاروسل از دادهٔ نمایشی و ساختگی تهیه شده…») but the exporter writes only `entry.text` + hashtags. Pasted captions therefore present invented scenes/times («امروز هم همین اتفاق افتاد», 014) with no in-caption demo label; only the slide footer carries it. Add the disclaimer as a final caption line in the exporter (or a conscious decision recorded in `info.txt`).
- **B3 — Approval gate bypassed by design, unstated in pack**: all 18 drafts are `state: drafted`. `validate.mjs` passes, but no draft is approved. `info.txt` tells the operator to schedule manually with no warning that approval (per playbook: explicit approval, 72h expiry) has not been recorded. Add state + "not approved in Social Studio" line to `info.txt`, or record approval before export.
- **E1 — No `--help`/unknown-arg guard**: any invocation without `--only` runs a full export including `rmSync` of every pack directory. Observed live. Exit 2 on unknown args.
- **E2 — Partial-failure leaves partial packs**: `rmSync(dest)` then copy loop; a failure/collision mid-copy leaves B1-style packs with no marker. Add a completion stamp (e.g. `info.txt` written last already helps) plus a post-run self-check printout (count per pack). The other 17 packs currently verify complete by listing.
- **E3 — Alt texts are fa-only**: drafts store a single `altText` per asset (no per-locale alt). `alt-texts.txt` is therefore Persian even for en/ar/de packs. Acceptable if posting fa-primary; state it in `info.txt`. Also assert asset order by filename suffix inside the exporter instead of trusting array order.
- **E4 — `info.txt` slot is ISO-only** (`2026-12-27T18:00:00+03:30`): add a human Tehran label and the next slot, so a tired operator at 02:00 doesn't schedule into the wrong 3h window. Add a tick checklist (10 slides counted / caption-fa pasted / alt entered / slot set) — the manual-upload error mode is skipping one.
- **E5 — No content equivalence check**: packs copy from `03-Processed-Assets`, while drafts reference staged hashed files (`19c45…-cr-001-version-01.jpg`). Equivalence is assumed from the renderer, never hashed. One-line fix: compare/copy-verify `sha256` from `draft.assets` against pack files and print mismatches.
- **E6 — No dimensions assertion**: playbook spec is 1080×1350 (4:5). Exporter checks count only. Add width/height read from the draft asset metadata (`width`/`height` fields exist) before copying.
- **E7 — Draft matching was rewritten mid-flight** (lines 30–33): new logic prefers `${ep.id}.json` then substring `case-room-<slug-suffix>`. Matches all 18 current filenames, but `--only` smoke test (one episode, `--only=cr-006-delivery`) should be run after freeze to prove B1's fix path.

### Upload checklist (what "complete" should mean per pack)

- [ ] 10 slides present, `01.jpg…10.jpg`, correct episode (cover title matches pack name).
- [ ] `caption-fa.txt` pasted whole (incl. hashtags after blank line); disclaimer line present once B2 is fixed.
- [ ] Alt texts entered per slide in the upload UI (note: per-slide alt entry differs between the IG app and Meta Business Suite — `info.txt` should say which flow was intended).
- [ ] Slot set to the Tehran time in `info.txt` (3h cadence; verify no duplicate with previous pack).
- [ ] Approval recorded (Social Studio or explicit chat approval) before scheduling — currently **not done for any of the 18**.
- [ ] 018 count fix («ده» → eighteen phrasing) and de register fix (003/004) applied to drafts **and re-exported**, since packs copy draft text verbatim.
- [ ] 006 pack regenerated and verified (B1).

## 6. DO-NOT-UPLOAD list (in order)

1. **018** until «این ده پرونده» / "ten dossiers" is corrected in all four locales and the pack re-exported.
2. **006** until its pack actually contains slides 01–06.
3. **003 (de)** if posting German — Sie/du mix + «der letzten Slide». (fa/en/ar fine.)
4. **Any episode** until the disclaimer decision (B2) is made and approval is recorded (B3) — uploading the packs as-is today means unapproved drafts with unlabeled demo scenes in caption text.

Everything else above is watch-and-measure: the series is clean at word level, templated at corpus level, and the 3-hour cadence will surface completion decay on 012/015/016/013 first if it exists.
