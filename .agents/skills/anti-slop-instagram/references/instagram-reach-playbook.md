# Instagram reach playbook (honest version)

**No one can guarantee 100M views.** Distribution depends on Instagram's ranking, audience, timing, shares and luck. This playbook only controls the craft variables that correlate with reach: stopping the scroll, keeping attention through the carousel, giving a reason to save/forward, and making the account recognisable.

## What the reach variables actually are

- **Hook (slides 1–2):** a specific tension or useful promise in the first seconds; the cover must read at thumbnail size on a phone. Avoid vague inspirational lines and “5 tips” without a subject.
- **Retention (slides 3 → last):** one idea per slide, immediate payoff on slide 2, no filler intro slides, no repeated summary. Visual rhythm changes every slide or two.
- **Saves and shares:** useful artifacts — questions to ask, checklists, diagnostic maps, exact scripts, checklists to keep on the bench. End with a specific person/place to send it to; “save for your next order” works when the content is actually a reference.
- **Comments:** one honest debatable position or an open question that a professional can answer from their own experience; never bait.
- **Profile clicks:** show a consistent series identity (CASE ROOM case number, palette, 10-slide format) so a saved post leads somewhere recognisable.

## Carousel structure (CASE ROOM: 1080×1350, 4:5, 10 slides)

1. **Cover — case number + hook + visual promise.** Genre, title, one-line tension, unique motif art and a dossier fact strip. Readable at thumbnail size.
2. **Cold open — time/place scene.** A specific moment, three lines of dialogue, clock/time typography.
3. **Evidence A — a paper exhibit on a dark desk.** Document visual + rows + two margin annotations; everything is a synthetic demo file.
4. **Comparison — two versions/disciplines side by side.** Mismatched rows highlighted, verdict bar, boundary note.
5. **Root cause — blueprint map.** Four numbered nodes with one broken link, a break band and the verdict.
6. **Cost — typographic poster.** One giant word, concrete consequences, no invented metrics.
7. **Rule — bone-paper principle card.** Big takeaway + 3–4 numbered rules; screenshot-worthy.
8. **In Morvariz — one case-record ledger.** Timestamped events showing how the product holds the truth.
9. **Bench card — a physical card to save.** Topical checklist with punch holes, barcode and footer.
10. **Closing — quote, share trigger, next episode teaser.** Series sign-off.

Design: CASE ROOM zine system in `compose-case-room.cjs` + `case-room-zine-style.cjs` — warm newsprint, Lalezar + Shabnam, hand-inked rough SVG motifs, cut-paper strips, tape and halftone; three volume accents (vermilion/teal/ochre) group six episodes each. Vary motif, evidence visual, cover composition and collage placement; never ship screenshots or generic cards. Batch target: 18 posts / 180 slides in order starting from episode 001.

## Caption formula

- **Line 1:** concrete hook/scene; repeats the cover tension in a fresh way (not copy-paste).
- **Lines 2–4:** short narrative/diagnosis with specific details, varied sentence length.
- **Value:** the list, questions or script from the carousel in prose/list form; each item should add something beyond the slide.
- **Boundary:** honest limit or demo note if relevant (no fake claims).
- **Action:** one natural next step — save/forward/question; no generic “link in bio” as the only payoff.
- **Hashtags:** 0–3 topical tags at the end; house style 3. Avoid hashtag walls and unrelated trending tags.

## Morvariz content pillars

## Main pillars / volumes (18-episode arc)

- **دفتر اول — گم‌شده‌ها (001–006):** handoff/version loss, unclear scan, urgent order, shade reference, quality release warning, delivery record.
- **دفتر دوم — پول، قفسه، دستگاه (007–012):** invoice without statement, empty shelf, sleeping machine, price after work, uncounted rework, month-end stock count.
- **دفتر سوم — آدم‌ها و حافظه (013–018):** new technician old case, clinic asks where is my case, shift handoff, nameless approval, files only on phones, the case that survives tomorrow (finale).

Keep the strongest human/curiosity hooks for covers; utility checklists for saves; one concrete operational truth per episode grounded in real Morvariz capabilities and labelled synthetic demo data.

## Scheduling and approval (Morvariz Social Studio)

- Policy source of truth: `tools/social-studio/config/calendar-policy.json` and `platforms.json`.
- Campaign cadence request: every 3 hours = 8 posts/day, 180-minute minimum gap, all-day windows; policy values live in `tools/social-studio/config/platforms.json` and `calendar-policy.json`. Approval still expires after 72h.
- Staged drafts stay `validated` until the user explicitly approves in chat; `approve-and-publish.mjs` or `approve.mjs` records approval, then `publish-due.mjs` publishes due approved posts when live gates pass.
- Live publishing requires Meta credentials in `.env.social`, `config/accounts.json`, valid `runtime/LIVE_ENABLED`, target confirmation, no `runtime/PAUSED` and no `runtime/DRY_RUN`. Never bypass these gates; if Meta is not configured, remain in dry-run and say so.
- Instagram's own spam/rate heuristics are outside this repo. 8 carousels/day is an aggressive cadence; monitor saves/reach and be ready to lower it if the account is throttled.

## Measure and iterate

Track saves, shares and watch-through / carousel completion first, then reach and profile actions. Compare covers/hooks for the same pillar on later posts; keep the visual system stable while testing one variable at a time. Delete repeated or low-signal formats rather than adding more. Never promise or report fabricated metrics.
