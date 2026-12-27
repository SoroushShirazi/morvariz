# Review 019 — Agent 07: Anti-Slop & Originality Critic

**Target:** `CR-019 · cr-019-access` — «کلید کار دست کیست؟»
**Files audited:**
- `tools/social-studio/content/drafts/2026-12-30-case-room-019-access.json`
- `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` (lines 1004–1128, `cr-019-access`)
- Comparison corpus: all 18 earlier episodes (`case-room-data.cjs` 001–008 + `case-room-data-extra.cjs` 009–018), plus `compose-case-room-v2.cjs` variant map
- Rules: `.agents/skills/anti-slop-instagram/SKILL.md`, `references/anti-slop-playbook.md`, `references/instagram-reach-playbook.md`

**Tool run:** `node .agents/skills/anti-slop-instagram/scripts/slop-audit.mjs --file tools/social-studio/content/drafts/2026-12-30-case-room-019-access.json` → `[OK] … هیچ یافته‌ای نبود (8 بخش)`. See §6 for why that clean pass is misleading.

---

## 1. Verdict

**Anti-slop / originality score: 4 / 10.**

The episode is competent, readable and factually safe, but it is the most template-fatigued episode since the start of the third volume. The failure mode is a sequel to 016 (`signature`) and 005 (`release`), the lesson is generic RBAC that any SaaS could paste, the same four facts are stated five times across slides and again in the caption, and the caption's second paragraph opens with a textbook AI staging move that `slop-audit` does not catch. The cold-open dialogue is the one genuinely good piece of writing and should be protected in any rewrite.

| Dimension | Score | Note |
|---|---|---|
| Topic freshness | 4/10 | Nameless approval already done in 016; release decision in 005; new technician in 013 |
| Specificity to Morvariz (C3) | 3/10 | Rule/bench/caption = IAM textbook (unique account, least privilege, SoD, portal scope) |
| Non-redundancy (deletion test) | 3/10 | 4 facts repeated on slides 4, 7, 8, 9 + caption P3; caption P1 ≈ slide 2 verbatim |
| Writing patterns (banned shapes) | 4/10 | «مشکل فقط … نبود» in all 4 locales; «X نیست؛ فقط Y» closing; 15× «فقط» |
| Hook / cover earns tap | 5/10 | Stakes are concrete, but leads with mechanism not consequence; same "بود… نداشت" formula as 004/016 |
| CTA / share trigger | 3/10 | 19/19 same «این را برای … بفرست» frame; weaker than the specific actions in 010–018; vague urgency |
| Series continuity | 4/10 | «فصل تازه» with Vol-1 vermilion and no volume identity; teaser copied from 018 |

---

## 2. What actually works (keep)

- **Slide 2 dialogue.** «گفتند با حساب پذیرش وارد شوم.» / «ترخیص را چه کسی ثبت کرد؟» / «آن روز من سر کار نبودم.» — three real voices, a human alibi, no adjectives. This is the strongest asset. It is also the only *dental-lab-specific* moment in the episode: the receptionist's absence is why "who pressed release" becomes unanswerable.
- **Title↔rule motif link.** «کلید کار» on the cover echoes «کلید کار خودش» in the rule statement — the only place where the metaphor chain is deliberate.
- **Honesty boundaries.** Demo note present in caption (all 4 locales) + `disclaimers` + `subtitle` «گزارش نمایشی — بدون داده واقعی» + per-asset notes. No fabricated metrics, no fake studies, no fake authority.
- **Locale parity.** en/ar/de say the same four facts without drift or added claims.

---

## 3. Findings (harsh)

### F1 — Caption opens paragraph 2 with a banned "not just X" staging move, in all four locales (P0)

`caption.fa` P2: **«مشکل فقط یک رمز مشترک نبود.»** — this is the Persian shape of the playbook §5b staging tell «نه فقط X، بلکه Y» (and the English "It's not just X, it's Y"). Rendered in the other locales with the same move:
- en: "Shared logins **do more than** blur names."
- ar: «المشكلة **لا تتوقف عند** كلمة مرور مشتركة.»
- de: "Gemeinsame Zugänge **verwischen mehr als nur** Namen."

Four out of four locales open the diagnosis by negating a strawman. `slop-audit` passes it because its `SLOP_FA_NOT_ONLY` regex requires «بلکه/در واقع» and its English regex requires `not just/not only … but` — none of these four variants match. This is the single clearest AI-slop tell in the draft.

### F2 — Caption P1 is a near-verbatim copy of slide 2 (P0)

| Field | Text |
|---|---|
| `scene.lead` (slide 2) | «تکنسین تازه‌کار برای باز کردن فایل طراحی، رمز حساب پذیرش را گرفت. همان حساب **روز بعد** برای ثبت ترخیص استفاده شد و حالا معلوم نیست تصمیم مال چه کسی بود.» |
| `caption.fa` P1 | «تکنسین تازه‌کار برای باز کردن فایل طراحی، رمز حساب پذیرش را گرفت. همان حساب **فردا** برای ثبت ترخیص یک کار استفاده شد و اسم صاحب تصمیم معلوم نبود.» |
| `coverHook` (slide 1) | «یک رمز بین سه نفر می‌چرخید. ترخیصی که روی آن حساب ثبت شد، اسم آدمش را نداشت.» |
| `evidence.rows[2]` (slide 3) | «ترخیص · روی همان حساب ثبت شد» |
| `root.nodes[2]` (slide 5) | «ترخیص ثبت شد · نام صاحب حساب، نه آدم کار» |
| `cost.impacts[0]` (slide 6) | «تصمیم اشتباه به نام آدم اشتباه ثبت شد» |
| `altText` (draft) | «…روز بعد ترخیص روی همان حساب ثبت شده است.» |

The same single beat ("release recorded under reception's account, name unknown") is told seven times before slide 7. The playbook says the caption is the *expanded article, not a repeat of the slides*; here it is word-for-word the slide-2 lead with «روز بعد» → «فردا» and one added «یک کار». Deletion test: delete P1 and nothing is lost that slides 1–2 did not already say.

### F3 — Four facts restated on five surfaces; the bench card is not an artifact (P0)

Map the four prescriptions:

| # | `compare` (slide 4, col b) | `rule.points` (slide 7) | `morvariz.rows` (slide 8) | `bench.items` (slide 9) | `caption` P3 |
|---|---|---|---|---|---|
| 1 | حساب خود هر نفر | حساب شخصی: هر نفر با حساب خودش وارد شود… | تکنسین با حساب خودش وارد شد | هر نفر با حساب شخصی خودش وارد می‌شود | هر نفر باید حساب خودش را داشته باشد… |
| 2 | فقط نقش‌های مجاز (دیدن قیمت) | کمترین دسترسی: فقط بخش‌هایی که کارش لازم دارد… | تکنسین … بخش‌های بیرون نقشش را ندید | نقش هر نفر با کارهایی که واقعاً انجام می‌دهد می‌خواند | …فقط همان بخش‌هایی را ببیند که برای کارش لازم است |
| 3 | ثبت ترخیص فقط نقش دارای مجوز کیفیت | تفکیک ترخیص: ثبت ترخیص و تصمیم‌های مالی هرکدام مجوز جدا دارند | ثبت ترخیص فقط برای نقش دارای مجوز کیفیت باز است | دسترسی ترخیص و مالی از دسترسی تولید جداست | ترخیص و تصمیم‌های مالی مجوز جدا دارند |
| 4 | پرتال کلینیک فقط امکانات پرتال | پرتال کلینیک: کاربر کلینیک فقط امکانات پرتال را ببیند… | حساب پرتال فقط امکانات پرتال را دارد… | حساب کلینیک فقط وارد پرتال می‌شود | حساب کلینیک هم فقط به پرتال می‌رسد… |

Consequences:
- The **rule slide** and the **bench card** are the same card twice, in the same order, with the same vocabulary. The reach playbook asks the bench card to be a *physical artifact to save* (topical checklist with punch holes/barcode). Right now it duplicates slide 7 word-for-word and adds zero new utility, so it fails the load-bearing test.
- The **caption P3** is the same four facts a fifth time instead of adding anything beyond the slides.
- Inside `cr-019-access`, «حساب» appears 34×, «نقش/دسترسی/ترخیص» 17× each, «فقط» 15×, «رمز/مشترک» 11× each. The episode circles one vocabulary set and never introduces a new concrete detail after slide 3.

### F4 — Generic RBAC; C3 violation; no Morvariz point of view (P0)

Check the rule statement against the attribution test: «هر نقش، فقط کلید کار خودش را دارد.» → unique accounts, least privilege, separation of duties, portal scoping. This is the **textbook IAM compliance quartet**; it could be pasted from any dental lab SaaS (or any SaaS) onboarding deck. Specifically:
- `rule.points` titles «حساب شخصی / کمترین دسترسی / تفکیک ترخیص / پرتال کلینیک» are literally the four standard control names.
- `morvariz.rows` never names a real product primitive beyond the generic «نقش»، «مجوز کیفیت»، «پرتال». Compare with 007 (`برآورد` vs `ماندهٔ قطعی`) or 008 (`لات، رزرو، مصرف`) which name Morvariz-specific distinctions. 019 has no equivalent: what *specifically* does Morvariz separate that a spreadsheet password policy does not? Which fields does a production role *not* see? Does a clinic user see internal notes, price list, technician names? Those are the answers only Morvariz could give — and they are missing.
- Point of view (C5): the only claim is "shared passwords are bad". No position on why labs *actually* share credentials (shift change, a technician without a seat/licence, a manager who doesn't want to bother creating accounts) and no retort. That real-world friction is where the originality would live.

### F5 — Recycled topic: 019 is the third pass over "nameless approval", with a recycled protagonist (P1)

| Prior episode | Beat | What 019 reuses |
|---|---|---|
| **005-release** | Release decision with an unresolved flag, who decided? | Release decision whose author is unknown |
| **016-signature** | «امضای پایین فرم» — «تأیید بدون نام و تاریخ، فقط یک امضای تنهاست»; cost slide «تصمیم بی‌نام»; scene: «این تغییر را چه کسی تأیید کرد؟» | Same failure mode (nameless approval), same motif word «بی‌نام» used 3× in 019 (`evidence.stamp` «بی‌نام», `evidence.notes[0]` «بی‌نام می‌کند», old cost title in the same family) |
| **013-newtech** | «تکنسین جدید، پروندهٔ قدیمی» — new technician as protagonist | «تکنسین تازه‌کار» as protagonist again |
| **003-urgent** | «تا شب لازم دارم» urgency | «پذیرش» as the blamed party (as in 001, 002, 006, 013, 014, 016, 017) |

So the cover promise («کلید کار دست کیست؟» + nameless release) reads to a returning follower as *016 with passwords*. The differentiator (shared account → wrong name on a release, 016 was unsigned form, 005 was ignored warning) is real but thin; the cover does not signal "this is new": it signals "another episode where nobody knows who approved".

### F6 — House tics, now past their expiry date (P1)

Measured across all 19 episodes loaded from `case-room-data.cjs`:

| Tic | Occurrences | 019's instance |
|---|---|---|
| Closing quote = antithesis epigram («X نیست»، «A، نه B»، «X نیست؛ Y است/فقط Y») | ~12 of 18 prior + 019 | «رمز مشترک کار را جلو نمی‌برد؛ **فقط** صاحبش را پنهان می‌کند.» — same «؛ فقط» shape as 010 «…فقط شروع یک مذاکره است» and 016 «…فقط یک امضای تنهاست», and repeats «رمز مشترک» for the 3rd time in the episode |
| Cover title noun phrase cut from pattern bank: «X بی‌Y» / «X که Y» | 001–018 majority | 019 switches to a riddle question «کلید کار دست کیست؟» (only 014 was question-like). Slightly fresher, but then the hook's payload is «اسم آدمش را نداشت» — the same absence formula |
| Cover hook = two past-tense sentences ending in negation «… نداشت/نبود/نمی‌کرد» | 004, 006, 014, 016, 017, 019 | «یک رمز بین سه نفر می‌چرخید. ترخیصی که روی آن حساب ثبت شد، اسم آدمش را نداشت.» — 004 is «کد رنگ در یک پیام بود… هیچ‌کدام روی پرونده نبود», 016 «فرم امضا شده بود، اما هیچ‌کس یادش نبود…». Same cadence |
| Closing CTA starts «این را برای … بفرست.» | **19 of 19** (incl. 019) | «این را برای مدیر لابراتوار بفرست.» — identical addressee to 007 and 013; caption adds «تا قبل از فصل شلوغی» (vague urgency, 48 occurrences of «قبل از» across corpus) |
| Caption P4 = bare demo disclaimer as its own paragraph | 001, 002, 003, 008, 009, 012, 013, 016, 019 | identical boilerplate |
| Rule-of-three | structural | `cost.impacts` = 3 items at **37 / 37 / 36 chars** (metric-parallel triplet, the most obviously machine-balanced line in the episode); caption P2 triplet «دیدن لیست قیمت، ثبت ترخیص و تغییر عددهای مالی»; caption P3 three parallel prescriptions |
| «معلوم نیست / معلوم نبود» as the go-to tension phrase | 15× in corpus; 2× in 019 | scene lead, evidence note («نامشخص»), caption P1 |
| «دست‌به‌دست می‌چرخید» | 2× in 019 only | evidence row 1 + morvariz footer («رمزی که دست‌به‌دست می‌چرخد») — same image twice |

The CTA regression deserves a separate note: episodes 004, 005, 010, 011, 014, 015, 017, 018 wrote a **specific, do-this-tomorrow action** in the caption closing paragraph («دفعهٔ بعد که کاری برای بازسازی برگشت، قبل از شروع دوباره علت را روی همان کار ثبت کن…»). 019 drops back to the generic 001-era «این را برای … بفرست تا قبل از فصل شلوغی…» — the weakest format in the series and the one the reach playbook explicitly warns about when it is the *only* payoff.

### F7 — Does the cover hook earn the tap? (P1)

Title «کلید کار دست کیست؟» (18 chars) + hook (76 chars) «یک رمز بین سه نفر می‌چرخید. ترخیصی که روی آن حساب ثبت شد، اسم آدمش را نداشت.»

**Read at thumbnail size, as a lab manager scrolling:**
- The title is a riddle with no stake. It could be about security, about delegation, about an absent technician, about shift handoff (coverage overlaps 013/015). It does not name a dental-lab object (case, release, price list, clinic).
- The hook opens on mechanism («یک رمز بین سه نفر می‌چرخید») — a *description of a password habit*, the least visual, least feared thing in the episode. The actual stakes — reception was off that day; anyone with that login could see the price list; a release got stamped under the wrong person's name — are on slides 2–4, not on the cover.
- The hook's second sentence is an abstraction («اسم آدمش را نداشت») where the cold open has the far sharper human fact: «آن روز من سر کار نبودم.» The cover hides its best line.
- Compared with 005 «هفت بررسی از هشت آماده بود؛ یک مورد بازِ بازبینی هنوز باز بود. کسی نمی‌خواست دیده شود.» or 003 «تا شب لازم دارم…» — 019's hook has no quoted speech, no number, no specific object, no tension between two people. 76 chars of narration.
- `altText` then repeats the hook verbatim in the caption P1 — the tap-earning line is told three times as narration before any new information.

Verdict: **partially earns the tap** (a release under the wrong name is a real fear), but the packaging leads with the password, not the wrong name. It should lead with the human clash.

### F8 — Series continuity / structural slop (P1, partly visual)

- **No volume identity for "فصل تازه".** 001–006 = دفتر اول (vermilion #E4491F), 007–012 = دفتر دوم (teal), 013–018 = دفتر سوم (ochre). 019 says «فصل تازه» on the stamp and «پروندهٔ ۰۱۹ · فصل تازه» but reuses the **Vol-1 vermilion accent** and the old «اتاق پرونده» stamp without declaring «دفتر چهارم» or a new accent. Either commit to Volume 4 identity or don't announce a new season. (Owner: visual/strategy.)
- **Teaser is copy-paste filler.** `closing.next` = «قسمت بعد: پرونده‌های تازه از اتاق پرونده» — 018's next was «پایان دفتر سوم · فصل بعد: پرونده‌های تازه». 019 just repeats «پرونده‌های تازه». Every episode 001–017 gave a *named* next case («پروندهٔ بعدی: اسکن ناقص»، «پروندهٔ بعدی: تحویل شیفت»، …). 019 abandons the best retention device in the series.
- **Layout skeleton fallback.** `compose-case-room-v2.cjs` VARIANTS map (lines ~587–600) has entries through `'cr-018-finale'` but **no `'cr-019-access'` entry**. Per line 993 the renderer falls back to `{ cov:'A', sc:'A', ev:'A', cm:'A', rt:'A', ct:'A', rl:'A', lg:'A', bn:'A', cl:'A' }` — the all-A default skeleton, i.e. visually 001/002/003 again. Flagging for the visual reviewers; at minimum register a variant row so 019 is not the one episode that looks like a template.
- **Meta labels.** `altText`/notes all say «دادهٔ نمایشی و ساختگی» — fine; caption P4 disclaimer is rote but required. Keep.

### F9 — Evidence / cost copy is flat

- `evidence.title` «هر کار با یک حساب، به نام هیچ‌کس» + stamp «بی‌نام» — repeats the 016 «بی‌نام» motif a third time and the title is a second epigram before the rule slide.
- `evidence.rows` row 1 «رمز بین سه نفر دست‌به‌دست می‌شد» and `morvariz.footer` «رمزی که دست‌به‌دست می‌چرخد» — same image twice.
- `cost.lead` «وقتی همه با یک حساب وارد می‌شوند، ترخیص و قیمت هم برای هر کسی که وارد شود باز است.» and `compare.note` «وقتی همه با یک حساب وارد می‌شوند، معلوم نیست چه کسی چه کاری کرده است.» — two consecutive «وقتی همه با یک حساب وارد می‌شوند» openers; same construction is also in `cost.word`/title family. It reads as a template slot filled twice.
- `root.statement` «رمز بین سه نفر مشترک بود و هیچ‌کس نمی‌دانست کار با کدام حساب ثبت شده است.» — again the hook beat, fourth restatement; and it contradicts slide 2's own facts: the work *was* recorded under reception's account, what is unknown is *which person* used it. Precision loss, not just style.

---

## 4. Concrete rewrites (length-checked against the current render fit)

Character counts are measured the same way as the current fields. All rewrites are ≤ the longest existing equivalent or within the observed range (coverHook range across 001–018: 57–89; closing.quote ≤56; closing.next ≤40; rule statement ≤55; bench items ≤53).

### 4.1 Cover (slide 1)

| Field | Current | Proposed | Chars (new / old) |
|---|---|---|---|
| `coverTitle` | کلید کار دست کیست؟ | **ترخیص با رمز پذیرش** | 18 / 18 |
| `coverTitle` alt | — | امضای پذیرش، کار تکنسین | 23 / 18 (if room) |
| `coverHook` | یک رمز بین سه نفر می‌چرخید. ترخیصی که روی آن حساب ثبت شد، اسم آدمش را نداشت. | **تکنسین تازه‌کار با رمز پذیرش وارد شد و ترخیص را ثبت کرد. پذیرش آن روز سر کار نبود.** | 82 / 76 |
| `coverStamp` | پروندهٔ ۰۱۹ · فصل تازه | پروندهٔ ۰۱۹ · دفتر چهارم (if Vol 4 confirmed) | 20 / 20 |

Why: title names a dental-lab object and a wrong-name act (release with reception's password), not a riddle. Hook leads with the human alibi from the cold open — the best line in the episode — and drops the «…نداشت» formula. The clash ("reception wasn't even at work") is the reason to swipe.

### 4.2 Rule slide (slide 7) — make it Morvariz-specific, not IAM textbook

| Field | Current | Proposed |
|---|---|---|
| `rule.statement` | هر نقش، فقط کلید کار خودش را دارد. | **هر نفر حساب خودش را دارد؛ ترخیص امضای خودش را می‌خواهد.** (55 chars) |
| point 1 title/text | حساب شخصی / هر نفر با حساب خودش وارد شود؛ رمز همکار دسترسی نیست. | حساب شخصی / **تکنسین تازه‌کار با حساب خودش وارد شود، نه با رمز پذیرش.** (55) |
| point 2 | کمترین دسترسی / فقط بخش‌هایی که کارش لازم دارد دیده و تغییر داده شود. | **لیست قیمت** / **دیدن لیست قیمت برای نقشی که با قیمت کار ندارد، بسته بماند.** (58) |
| point 3 | تفکیک ترخیص / ثبت ترخیص و تصمیم‌های مالی هرکدام مجوز جدا دارند. | تفکیک ترخیص / **مهر ترخیص فقط دست کسی باشد که مجوز کیفیت دارد؛ مالی جای دیگری است.** (66) |
| point 4 | پرتال کلینیک / کاربر کلینیک فقط امکانات پرتال را ببیند، نه بخش‌های داخلی لابراتوار. | پرتال کلینیک / **کاربر کلینیک وضعیت کار را ببیند، نه یادداشت‌های داخلی و لیست قیمت را.** (69) |

Every line now names a lab object (تکنسین تازه‌کار، لیست قیمت، مهر ترخیص، مجوز کیفیت، یادداشت داخلی) instead of an abstract control name. Titles 1/3/4 stay short for the renderer; title 2 can stay «کمترین دسترسی» if the renderer needs a 2-word label — but then the text must carry the price-list example as above.

### 4.3 Bench card (slide 9) — turn the duplicate into a second artifact: a 60-second audit, not the rule slide again

| Field | Current | Proposed |
|---|---|---|
| `bench.title` | قبل از دادن دسترسی، این چهار خط را چک کن. | **قبل از بستن رمز قدیمی، این چهار جا را ببین.** (43 chars) |
| item 1 | هر نفر با حساب شخصی خودش وارد می‌شود | **ترخیص‌های امروز با کدام نام ثبت شده‌اند؟** (40) |
| item 2 | نقش هر نفر با کارهایی که واقعاً انجام می‌دهد می‌خواند | **تکنسین تازه‌کار حساب خودش را دارد یا رمز پذیرش را؟** (50) |
| item 3 | دسترسی ترخیص و مالی از دسترسی تولید جداست | **لیست قیمت برای نقش تولید باز است؟** (33) |
| item 4 | حساب کلینیک فقط وارد پرتال می‌شود | **حساب کلینیک کجا تمام می‌شود؟** (28) |

Four diagnostic questions the manager can actually ask at the bench; they test the rule instead of repeating it. Zero overlap with `rule.points` wording.

### 4.4 Closing (slide 10)

| Field | Current | Proposed | Chars (new / old) |
|---|---|---|---|
| `closing.quote` | رمز مشترک کار را جلو نمی‌برد؛ فقط صاحبش را پنهان می‌کند. | **وقتی ترخیص را حساب پذیرش می‌زند، هیچ‌کس امضا نکرده است.** | 55 / 56 |
| `closing.cta` | این را برای مدیر لابراتوار بفرست. | **سر شیفت بعد، نقش‌ها را با مدیر یک بار باز کنید.** or **با مدیر، سر شیفت بعد نقش‌ها را باز کن.** | 47 / 33 (or 38) — if the 33-char cap is hard, use the 38-char variant or split into two lines |
| `closing.next` | قسمت بعد: پرونده‌های تازه از اتاق پرونده | **پروندهٔ بعدی: فایلی که با پیام حذف شد** | 37 / 40 |

Quote drops the «X نیست؛ فقط Y» shape and the third «رمز مشترک». CTA gives a second, specific action (sit down at next shift) rather than only "forward". Teaser restores the 001–017 named-next-case device. If the 33-char cap on `closing.cta` is hard, use **«با مدیر، سر شیفت بعد نقش‌ها را باز کن.»** (38) — still breaks «این را برای … بفرست».

### 4.5 Caption (fa) — expanded article, not the slide text

Current lengths: P1 142, P2 196, P3 199, P4 45, P5 80. Proposed:

- **P1 (replace verbatim scene copy with the article's own telling, 171 chars):**
  «پذیرش رمزش را به تکنسین تازه‌کار داد تا فایل طراحی را باز کند. فردا همان حساب ترخیص یک کار را ثبت کرد و در سوابق، تصمیم به نام پذیرش نشست؛ کسی که آن روز اصلاً سر کار نبود.»
- **P2 (kill «مشکل فقط … نبود»; no triplet; keep ~190):**
  «وقتی برای هر نفر نقش جدا تعریف نشده باشد، هر کسی با آن حساب وارد شود لیست قیمت را می‌بیند و می‌تواند ترخیص بزند. بعد اگر ردیفی عوض شود، اولین سؤال این است: با کدام حساب؟ و جوابی نیست.»
- **P3 (add a diagnostic the slides don't have; replace the fifth repetition of the four rules, ~240):**
  «برای شروع، یک کار تمام‌شده را باز کن و ببین ترخیص با کدام حساب ثبت شده. اگر جواب «حساب پذیرش» یا «حساب مشترک» بود، نقش‌ها هنوز تعریف نشده‌اند: حساب هر نفر شخصی است، ترخیص از مالی جدا و حساب کلینیک فقط در پرتال.»
- **P4 (keep, required):** «این پرونده نمایشی است و داده‌هایش ساختگی‌اند.»
- **P5 (replace generic share + vague «قبل از فصل شلوغی» with a concrete moment / second person, ~105):**
  «مدیر لابراتوار را می‌شناسی که هنوز با رمز پذیرش وارد می‌شود؟ همین کارت را برایش بفرست تا چهار سؤالش را روی میز ببیند.»

**Locale P2 openers (remove the "not just X" move):**
- en: «If roles are not set up, anyone who signs in with that account can open the price list, record a release or edit finance fields. When a row changes later, the first question is: under which login? And there is no answer.»
- ar: «عندما لا تُحدَّد الأدوار، يفتح من يدخل بذلك الحساب قائمة الأسعار ويستطيع تسجيل الإفراج. وعند تغيّر أي بند لاحقًا يكون السؤال الأول: بأي حساب؟ ولا جواب.»
- de: «Solange Rollen fehlen, kann jeder, der sich mit diesem Konto anmeldet, die Preisliste sehen und eine Freigabe buchen. Ändert sich später eine Zeile, lautet die erste Frage: unter welchem Zugang? Und es gibt keine Antwort.»

**Locale CTAs:**
- en: «Know a lab manager who still signs in with the reception login? Send them this card to run the four questions at the bench.»
- ar: «هل تعرف مدير مختبر لا يزال يدخل ببيانات حساب الاستقبال؟ أرسل له هذه البطاقة ليراجع الأسئلة الأربعة على الطاولة.»
- de: «Kennen Sie eine Laborleitung, die sich noch mit dem Annahme-Zugang anmeldet? Schicken Sie ihr diese Karte, damit die vier Fragen am Tisch landen.»

### 4.6 Smaller copy fixes (fit-neutral)

| Field | Current | Proposed |
|---|---|---|
| `evidence.title` | هر کار با یک حساب، به نام هیچ‌کس | **رد ترخیص: حساب پذیرش، بدون امضا** (31 chars / old 32) or **ترخیص با حساب پذیرش، بی‌امضا** (28) |
| `evidence.stamp` | بی‌نام | **بدون امضا** |
| `evidence.notes[0]` | دسترسی مشترک، سابقهٔ کار را بی‌نام می‌کند | **سابقهٔ کار نام صاحب تصمیم را گم می‌کند** |
| `root.statement` | رمز بین سه نفر مشترک بود و هیچ‌کس نمی‌دانست کار با کدام حساب ثبت شده است. | **رمز پذیرش بین سه نفر می‌چرخید؛ ترخیص روی همان حساب ثبت شد و معلوم نیست کدام نفر آن را زد.** (fixes the factual slip: the account is known, the person is not) |
| `cost.impacts[1]` | تیم برای پی‌بردن به تغییرها وقت گذاشت | **هر تغییر مالی تبدیل شد به حدس‌وگمان** (35 chars; breaks the 37/37/36 uniform triplet) |
| `cost.impacts[2]` | دسترسی مالی و ترخیص از کنترل خارج شد | **ترخیص و قیمت دست هر کس با آن حساب** (33; old 36) |
| `cost.lead` / `compare.note` | both start «وقتی همه با یک حساب وارد می‌شوند…» | keep `cost.lead`; change `compare.note` to **«وقتی دو نفر یک حساب دارند، سوابق نمی‌گوید تصمیم مال کدام‌شان بود.»** |
| `morvariz.footer` | هر کار با نام صاحبش ثبت می‌شود، نه با رمزی که دست‌به‌دست می‌چرخد. | **هر کار به نام کسی ثبت می‌شود که آن را جلو برده، نه حسابی که همه می‌شناسند.** (drop the 2nd «دست‌به‌دست») |
| hashtags | #Morvariz #اتاق_پرونده #دسترسی_و_نقش | fine (3 topical, unchanged) |

---

## 5. Top fixes (ranked)

**P0 — must fix before approval**
1. **Rewrite caption P2 in all 4 locales** to remove the "not just X" opener («مشکل فقط … نبود» / "do more than" / «لا تتوقف عند» / "mehr als nur"). [F1]
2. **Rewrite caption P1** so it no longer duplicates `scene.lead`; give the article its own telling. [F2]
3. **De-duplicate slides 7 / 8 / 9 and caption P3.** Rule = principle in lab-specific terms; bench = 60-second audit questions; caption P3 = diagnostic test + compressed fix. Same fact must not appear five times. [F3]
4. **Add Morvariz specificity and a POV.** Name the concrete objects (price list, release stamp, quality permission, clinic portal vs internal notes). If product cannot confirm exact permission names, keep the ones already in the data (`مجوز کیفیت`, `پرتال کلینیک`) and frame the claim as a Morvariz position, not generic IAM. [F4]

**P1 — should fix**
5. **Reorder the cover**: title «ترخیص با رمز پذیرش», hook uses «پذیرش آن روز سر کار نبود». Lead the tap with the human clash, not the password habit. [F7]
6. **Replace the closing epigram** «رمز مشترک … فقط صاحبش را پنهان می‌کند» with a claim that doesn't fit the «X نیست؛ فقط Y» house tic; replace CTA with a concrete second action; replace `closing.next` with a named next case. [F6/F8]
7. **Resolve "فصل تازه"**: declare دفتر چهارم (with new accent per owner's design) or drop the season announcement; register `cr-019-access` in `compose-case-room-v2.cjs` VARIANTS so it doesn't fall back to the all-A skeleton. [F8]
8. **Differentiate from 016/013 on the cover and opening**: if the episode must stay about shared accounts, make the framing "wrong name on the release" → "release signed by someone who wasn't at work", not "nobody knows who approved". The sequence 005 → 016 → 019 otherwise reads as three episodes of the same complaint. [F5]

**P2 — polish**
9. Apply §4.6 copy fixes (evidence title/stamp, root statement factual slip, cost impacts triplet, duplicate «وقت… گرفت/دست‌به‌دست»).
10. Vary `cost.impacts` lengths (37/37/36 is too metrically symmetric); avoid two consecutive «وقتی همه با یک حساب وارد می‌شوند» openers.
11. Add slide data to a lint pass (or a pre-render duplicate detector) — see §6.

---

## 6. Why `slop-audit` reported `[OK]` and what that does not cover

- `slop-audit.mjs` reads only `texts` in the **draft JSON** (captions + alt summary + hashtags). It never reads `case-room-data.cjs`, so the cover hook, scene lead, evidence, compare, root, cost, rule, morvariz, bench, closing quote/CTA/next and per-slide alt texts in the draft `assets[].altText` are **unaudited**. Most of this report's findings live there.
- Regex blind spots (evidence F1): `SLOP_FA_NOT_ONLY` requires «بلکه/در واقع» after «نه فقط/نه تنها» — «مشکل فقط … نبود» is not matched; `SLOP_EN_NOT_ONLY` requires "but/it's" — "do more than" is not matched; German "mehr als nur" and Arabic «لا تتوقف عند» are not in the patterns at all.
- No duplication or cross-episode similarity check exists; the 4-fact × 5-surface repetition, the P1≈slide-2 copy and the 19/19 CTA frame would all pass any number of lints.
- The audit is necessary, not sufficient. After rewrites, re-run `slop-audit.mjs` **and** `validate.mjs`, then re-render and re-check line fit for every changed field (lengths in §4 are within existing envelopes but the cover hook grows 76→82 and rule point 4 69 chars, both inside the observed 001–018 range of 57–89 hook / up to 68 rule text).

**Score restated: 4/10.** With P0 fixes + cover/closing rewrites this episode can reach 7/10; keeping the current copy as approved would put the first episode of the new volume below the bar set by 005, 007 and 016.
