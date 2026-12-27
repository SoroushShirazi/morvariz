# MORVARIZ CASE ROOM — Posting Strategy V4 (Agent 11)

**Scope.** Practical posting plan for the 18-carousels series (Persian-first; dental-lab
audience in Iran/MENA + diaspora). Sources read: episode titles/hooks/genres in
`Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` (CR-001–008) and
`case-room-data-extra.cjs` (CR-009–018), and the prior audit
`docs/creative-redesign/09-instagram-strategy.md` (cover/cadence/CTA findings from the
rendered covers and scheduling policy).

**Honest limit.** No reach/save/share/completion numbers exist in this repo and none are
invented or promised here. The hook ranking in §3 is a craft judgement (title specificity
at thumbnail size: question, number, code, time, or conflict verb), carried over and
re-checked from the prior audit. Times in §2 are audience-routine reasoning, not a claim
about any platform algorithm peak.

**One discrepancy to resolve before re-render.** The prior audit ranked CR-002 under the
rendered title «قالب برگشتی»; the current data file reads «اسکن ناقص». §3 ranks the
current data title. Confirm which string ships — the data file should be the single
source of truth before covers are re-rendered or approved.

---

## 1. Posting order — three theme arcs of 6, CR number = post order

Keep the episode numbering as the posting order and post each volume as one contiguous
block. Do not interleave arcs, and do not shuffle individual episodes for cold-start
effect: the next-episode teaser on each closing slide, the volume colour strip, and the
finale all depend on it.

| Arc | Episodes | Theme (fa / en) | Why this order works |
|---|---|---|---|
| **A — از کلینیک تا تحویل** | CR-001–006 | Clinic → dispatch: versions, intake/scan, urgent orders, shade, QC/release, delivery | Teaches the case journey front-to-back. A new viewer learns the vocabulary (نسخه، اسکن، ترخیص) before the money arc assumes it. |
| **B — پول، مواد، دستگاه** | CR-007–012 | Back office: invoices, materials, equipment, pricing, job costing, stock count | The "hidden truth" arc. It lands harder once Arc A has established that cases move clinic→lab→delivery. |
| **C — وقتی آدم‌ها نیستند** | CR-013–018 | Continuity: handover between people/shifts, approvals, files, the one lasting record | Emotional payoff arc. Every episode is some version of "the knowledge was in someone's head." CR-018 only works last, as a finale for people who followed the series. |

Practical consequences:

- **CR-018 must be the final post, in an evening slot** (see §2): its cover is the weakest
  cold hook in the set, but as a finale for existing followers that is acceptable — its
  job is a series-level save, not discovery.
- **Volume openers (CR-007, CR-013) are soft spots** — CR-013's title is the weakest
  volume-opener in the set. Give openers the morning slot with a clear caption lead-in
  ("دفتر دوم" / "دفتر سوم" framing) rather than reordering them away from position 1/7/13.
- State the arc name in the caption and the first comment (§5) so a late joiner can
  find the arc on the profile grid instead of needing episode 1.

## 2. Cadence and Tehran slots — retire the 00:00–06:00 slots

### Why the current schedule must move

Current `scheduledAt` values run every 3 hours, 8/day at the platform cap, including:

| Slot | Episodes affected |
|---|---|
| 00:00 Tehran | CR-003, CR-011 |
| 03:00 Tehran | CR-004, CR-012 |
| 06:00 Tehran | CR-005, CR-013 |

That collides with the repo's own quiet-hours policy for fa/ar (`22:30–07:30`, no post
goes out then even if the platform window is open — prior audit §6.1) and with the brief
for this plan (avoid 00:00–06:00 Tehran). It also wastes the set's two strongest covers:
#1 CR-003 (سفارش ۱۷:۵۰) and #2 CR-004 (رنگ A2 که A1 شد) would publish at midnight and
03:00 to a sleeping B2B audience.

### Recommended cadence

- **2 posts per posting day, 6 posting days per week** (Sat–Thu, the Iranian working
  week; Friday = rest/reply/catch-up day, no new post). 18 episodes complete in
  9 posting days — three posting days per arc.
- This replaces 8/day. At 8/day the series spends audience attention faster than a niche
  professional audience can plausibly save-with-intent, hits the daily cap with zero
  retry slack, and (per prior audit §6) a single deferred publish cascades into the next
  day's slots. Two slots/day also lets each bench card (slide 9) be *used* on a real
  workday before the next episode arrives.
- Guardrail: if completion decays arc-over-arc at the same slots (§6), drop to 1/day
  for the next volume before cutting anything else. Do not return to 8/day on habit.

### The two daily slots (all times Tehran, UTC+3:30)

| Slot | Time | Rationale |
|---|---|---|
| **Morning** | **09:30** | Lab/clinic day is starting: intake, scan and reception work is live, so a bench-card checklist can be used the same day. Dubai ≈09:00 (morning); Europe ≈07:00 (diaspora secondary at this slot). Odd-numbered episodes (arc openers) go here. |
| **Evening** | **20:00** | After the lab/clinic day, on phones at home — still well clear of the 22:30 quiet-hours start. Dubai ≈19:30 (evening), Berlin ≈17:30 winter / 18:30 summer (end-of-day), US East morning. Even-numbered episodes, incl. the CR-018 finale, go here. |

Notes: state the timezone in the scheduling tool, not in the caption. Publish all locales
(fa/en/ar/de captions already exist in the data) at the same slot — do not stagger
locales into extra slots; that multiplies cadence without adding posts. Re-check the
evening slot only if the launch window crosses Ramadan (evening routines shift); the
morning slot does not change.

### Example calendar (relative; lock dates only after copy freeze, §7)

| Posting day | 09:30 (Tehran) | 20:00 (Tehran) |
|---|---|---|
| 1 — Arc A | CR-001 نسخهٔ دوم را کی دید؟ | CR-002 اسکن ناقص |
| 2 — Arc A | CR-003 سفارش ۱۷:۵۰ | CR-004 رنگ A2 که A1 شد |
| 3 — Arc A | CR-005 ترخیص با یک هشدار | CR-006 تحویل بی‌امضا |
| 4 — Arc B | CR-007 فاکتور بی‌شاهد | CR-008 قفسهٔ خالی |
| 5 — Arc B | CR-009 دستگاهی که خوابید | CR-010 قیمت را بعد از کار گفتیم |
| 6 — Arc B | CR-011 دوباره‌کاری که شمرده نشد | CR-012 انبارگردی آخر ماه |
| — Friday | *(rest: replies, reshare of the week's bench cards)* | |
| 7 — Arc C | CR-013 تکنسین جدید، پروندهٔ قدیمی | CR-014 کلینیک زنگ می‌زند: کارم کجاست؟ |
| 8 — Arc C | CR-015 تحویل شیفت | CR-016 امضای پایین فرم |
| 9 — Arc C | CR-017 فایلی که فقط در گوشی توست | CR-018 پرونده‌ای که فردا هم هست (finale) |

Friday as the rest day falls naturally between Arc B and C in a Sat-starting week; a
single no-post day between arcs is a feature, not a gap — use it for comment replies,
not filler posts.

## 3. Cover hook strength — ranking of the 18 titles

Criterion: what survives at thumbnail size (title + hook strip). Strong = a concrete
token (time, shade code), a question, quoted speech, or a conflict verb a cold lab
worker recognises instantly. Weak = a topic label or abstract noun phrase whose tension
only exists in the small hook line. Titles are the current data-file strings (see the
CR-002 discrepancy note above).

| Rank | Ep | Cover title | Verdict |
|---|---|---|---|
| 1 | CR-003 | سفارش ۱۷:۵۰ | Two tokens, instant specificity — a clock time. Strongest title in the set. |
| 2 | CR-004 | رنگ A2 که A1 شد | Two shade codes in direct contrast; reads even tiny. |
| 3 | CR-014 | کلینیک زنگ می‌زند: کارم کجاست؟ | Direct speech + question every lab worker has heard verbatim. |
| 4 | CR-017 | فایلی که فقط در گوشی توست | Universally recognised situation; "فقط در گوشی تو" is the hook. |
| 5 | CR-001 | نسخهٔ دوم را کی دید؟ | Short question; abstract until the strip ("صف تولید هنوز نسخهٔ ۱ را می‌سازد") lands. Correct series opener. |
| 6 | CR-008 | قفسهٔ خالی | Two words, concrete strip (لات، رزرو). Paradoxical title — the block *was* on the shelf. |
| 7 | CR-009 | دستگاهی که خوابید | Vivid human verb for a machine; title carries a generic motif. |
| 8 | CR-006 | تحویل بی‌امضا | Two-word tension; strong strip, small type. |
| 9 | CR-005 | ترخیص با یک هشدار | Clear stakes + number in the hook (۷ از ۸); «ترخیص» needs domain context. |
| 10 | CR-007 | فاکتور بی‌شاهد | Short, but the «بیـ…» shape blurs against CR-006 «بی‌امضا» in the same feed week. |
| 11 | CR-002 | اسکن ناقص | Topic label, no question/number/conflict. The hook strip (گوشهٔ قوس پوشش نداشت) is stronger than the title. |
| 12 | CR-010 | قیمت را بعد از کار گفتیم | Honest-confession shape, but 5 words wrapping two lines. |
| 13 | CR-011 | دوباره‌کاری که شمرده نشد | Long relative clause; the money pain ("سه بار دوباره ساخته شد") is in the strip, not the title. |
| 14 | CR-016 | امضای پایین فرم | Descriptive noun phrase, no conflict verb or question. Strip carries the hook. |
| 15 | CR-013 | تکنسین جدید، پروندهٔ قدیمی | Two nouns + comma; جدید/قدیمی contrast only. Weakest volume opener. |
| 16 | CR-015 | تحویل شیفت | A topic label, not a hook; strip ("سه کار نیمه‌تمام از یاد رفت") does the work. |
| 17 | CR-012 | انبارگردی آخر ماه | Names an activity; promises nothing. |
| 18 | CR-018 | پرونده‌ای که فردا هم هست | Near-zero cold hook — acceptable **only** as the finale (§1). Never use as a discovery post or trailer. |

### Weak titles — one stronger alternative each (proposals, not applied here)

Adoption is a copy-owner decision; any adopted title changes the post hash and requires
re-approval before that episode's slot (prior audit §6.2). Alternatives below carry over
the prior audit's vetted proposals where they exist.

| Ep | Current (weak) | Stronger alternative (1 line) |
|---|---|---|
| CR-002 | اسکن ناقص | «یک گوشهٔ قوس جا ماند» |
| CR-005 | ترخیص با یک هشدار | «۷ از ۸ آماده؛ یک هشدار باز» |
| CR-007 | فاکتور بی‌شاهد | «دو عدد، یک مانده؟» (also breaks the 006/007 «بیـ…» adjacency) |
| CR-010 | قیمت را بعد از کار گفتیم | «قیمت، بعد از کار» |
| CR-011 | دوباره‌کاری که شمرده نشد | «سه بار ساخته شد؛ شمرده نشد» |
| CR-012 | انبارگردی آخر ماه | «عدد درست، لات گم» |
| CR-013 | تکنسین جدید، پروندهٔ قدیمی | «نفر قبلی رفت؛ کار نیمه ماند» |
| CR-015 | تحویل شیفت | «شیفت عوض شد؛ سه کار ماند» |
| CR-016 | امضای پایین فرم | «چه کسی تأیید کرد؟» |
| CR-018 | پرونده‌ای که فردا هم هست | «۱۸ پرونده؛ یک پروندهٔ ماندگار» — only if a cold audience must be addressed; otherwise keep the finale line. |

Keep titles as-is for ranks 1–10 (CR-001, 003, 004, 006, 008, 009, 014, 017) and let the
§2 slot assignment do the work. CR-006/007 adjacency and the 012→013 volume transition
remain the known soft spots; the alternatives above are the cheap fix if any re-render
happens anyway.

## 4. Save / share / comment triggers — by episode type, one ask per post

Every episode already carries both a save asset (slide 9 bench card, backed by the slide 7
rule) and a role-specific share ask on slide 10 (prior audit §4). The problem is asking
for **both, identically, 18 times** — 16/18 captions previously ended with the same
save-the-bench-card sentence (prior audit §5). Fix: **one primary action per episode**,
the same ask on slide 10 and in the caption's final sentence, rotating so no two
consecutive posts make the same ask. The bench card stays on slide 9 regardless — it is
the save asset even on share-first posts; only the *asked* action rotates.

| Episode type | Episodes | Natural trigger | Why |
|---|---|---|---|
| **Lifecycle checklist** (versions, scan intake, urgent intake, QC release, dispatch) | 001, 002, 003, 005, 006 | **Save** (bench card used on the next real case) — except 001, which is **Share** | A checklist is saved for the next shift; the ask names a moment ("قبل از آزاد کردن اسکن بعدی…"), not "save this post". CR-001 is share-first because its opener job is spreading the series premise to the team that lives in chat threads. |
| **Money / back-office truth** (invoice, pricing, rework cost, stock count) | 007, 010, 011, 012 | **Save** for 007/010/012 (month-end/report moments); **Share** for 011 | Finance/manager roles save for the next report; the uncounted-rework episode is a manager-to-manager forward, because the person who must hear it does not follow the lab account. |
| **Materials & machines** (shelf/lot, machine down) | 008, 009, 005 | **Share** (008) / **Comment** (009, 005) | 008 goes to the storekeeper/production manager by name. 005 and 009 are the series' two honest professional questions — see §5. |
| **People & continuity** (new technician, shift handover, approvals, phone-only files) | 013, 015, 016, 017 | **Share** (013, 017 — to a manager/team), **Save** (015 shift-end, 016 pre-approval check) | These are recognised by role, not by topic: the forward goes to the سرشیفت or مدیر لابراتوار. 015/016 bench cards are end-of-shift / before-signing artifacts, so they earn the save ask. |
| **Clinic-facing friction** (shade by phone, "کارم کجاست؟") | 004, 014 | **Share** | Both sides of the clinic–lab counter recognise the quoted situation; a DM forward to the counterpart role is the natural action. |
| **Finale / series index** | 018 | **Save (series)** only | One ask: save the collection. Drop the previous double ask (save + send). |

Rotation summary: **Save-first:** 002, 003, 006, 007, 010, 012, 015, 016 ·
**Share-first:** 001, 004, 008, 011, 013, 014, 017 · **Comment-first:** 005, 009 ·
**Series-save:** 018. No two consecutive episodes share a primary action.

## 5. First-comment strategy

The pinned first comment is posted by the account within minutes of publishing. Its job
is to do the one job the caption does not: name the role, the moment, or the question.
Persian first (matching the post); reply to commenters in their own language — the
captions already exist in en/ar/de, and a diaspora commenter answering in English should
get an English reply, not a Persian wall.

| Primary action | First-comment template | Example |
|---|---|---|
| Save-first | Name the slide-9 card and its use-moment; no second ask. | «کارت میز اسلاید ۹ برای قبل از قبول سفارش فوری بعدی است — چهار جواب، همان اول کار.» |
| Share-first | Name the exact role to forward to (never "share this" in general, never ask for public tags of clinics — DM forward is the private, professional route). | «این را برای مسئول پذیرشی بفرست که سفارش فوری می‌گیرد؛ چهار جای خالی همان‌جاست.» |
| Comment-first (005, 009 only) | One honest professional question with two real, defensible options. No yes/no bait, no engagement-pod phrasing. | CR-005: «هشدار باز را پنهان می‌کنید یا با دلیل رویش می‌مانید؟» · CR-009: «تاریخ سرویس دستگاه را کجا ثبت می‌کنید؟» |
| Finale (018) | Series index: where the previous arcs live. | «هر ۱۸ پرونده در مجموعه است؛ دفتر بعدی پرونده‌های تازه است.» |
| Every post | One line, unpinned-able below the above: the synthetic-demo reminder already required in captions («این پرونده نمایشی است…») stays in the caption, not repeated in the comment. | — |

Rules: (1) author replies to genuine role-identifiable comments during the next working
hours — the reply, not the pin, is what converts a commenter; (2) never post a
follow-up "comment for reach" bump; (3) state the arc ("دفتر دوم · پول، مواد، دستگاه")
in the first comment of each volume opener so late joiners can navigate; (4) on
comment-first posts, do not defend a "correct" answer in the thread — the episodes
(005/009) are built for a real split of practice.

## 6. Measurement basics (no targets, no promised numbers)

Track only what the platform returns. Compare **within the same arc and the same slot**
(morning vs evening is a variable, not noise to average away). Use each arc's own posts
as the baseline — medians computed from this series, not external benchmarks.

Per post, record: date/slot · episode · primary action · reach · profile visits/actions ·
**saves** · **shares/sends** · carousel completion / slide-by-slide views where provided ·
comments (count + how many are role-identifiable practitioners vs generic).

Review at each arc boundary (the Friday rest day), and change **one variable at a time**:

- **Completion first.** Slide-2→3 drop on the weak-slide-2 episodes (002, 005, 007, 012,
  013 per prior audit §2) is the earliest warning. If completion decays monotonically
  within an arc, lower cadence (§2 guardrail) before producing more episodes.
- **CTA test is built in:** compare save-first vs share-first episodes *within* an arc on
  saves and shares respectively. Never read a cross-arc difference as a CTA effect.
- **Watchlist:** CR-012, CR-013, CR-015, CR-016 (weakest covers) and every episode whose
  cover alternative (§3) was adopted — isolates whether the title fix did anything.
- **Slot check:** if evening posts systematically beat morning posts on completion across
  two arcs, that is evidence about *this* audience's routine — adjust the weaker slot,
  don't chase a platform-wide "best time" claim.
- Report numbers as recorded. If a signal is not returned by the platform for this
  account format, say so rather than estimating it.

## 7. Pre-publish checklist (handoff)

1. Resolve the CR-002 title discrepancy (rendered vs data file) and freeze final copy —
   *then* approve per episode/wave. Any post-approval text change voids that approval
   (72h window, prior audit §6.2); approve inside the window, not in one early batch.
2. Confirm no slot falls in 00:00–06:00 Tehran (or the repo's 22:30–07:30 quiet hours);
   delete or move any inherited 3-hourly `scheduledAt` values before scheduling.
3. Align slide-10 CTA and caption final sentence to the episode's single primary
   action (§4); write the first comment (§5) at scheduling time, not after.
4. Adopt or explicitly reject the §3 title alternatives for ranks 11–18; record the
   decision per episode so §6 measurement can isolate the effect.
5. Confirm the Friday rest day and the two daily slots (09:30 / 20:00 Tehran) in the
   calendar tool, with timezone set explicitly; all four locales publish together per slot.
