# Instagram reach playbook (honest version)

**No one can guarantee 100M views.** Distribution depends on Instagram's ranking, audience, timing, shares and luck. This playbook only controls the craft variables that correlate with reach: stopping the scroll, keeping attention through the carousel, giving a reason to save/forward, and making the account recognisable.

## What the reach variables actually are

- **Hook (slides 1–2):** a specific tension or useful promise in the first seconds; the cover must read at thumbnail size on a phone. Avoid vague inspirational lines and “5 tips” without a subject.
- **Retention (slides 3 → last):** one idea per slide, immediate payoff on slide 2, no filler intro slides, no repeated summary. Visual rhythm changes every slide or two.
- **Saves and shares:** useful artifacts — questions to ask, checklists, diagnostic maps, exact scripts, checklists to keep on the bench. End with a specific person/place to send it to; “save for your next order” works when the content is actually a reference.
- **Comments:** one honest debatable position or an open question that a professional can answer from their own experience; never bait.
- **Profile clicks:** show a consistent series identity (Field Notes number, palette, format) so a saved post leads somewhere recognisable.

## Carousel structure (1080×1350, 4:5)

1. **Cover — one hook + visual promise.** A tension the audience recognises, a clear topic, and a reason to swipe (“ببین این سه جای خالی کجاست”). Keep it to ~8–15 words.
2. **Slide 2 — pay the promise immediately.** The concrete scene or the key claim, not “in this post we will explain…”.
3. **Middle — one beat per slide.** Story → diagnosis → practical checklist, or question → answer → edge case. 6–10 slides total; 7–8 common.
4. **Last slide — takeaway + share trigger.** A line worth screenshotting and one natural action tied to the topic (send to a colleague, save for the next order, compare with your lab).

Design: see the Field Notes system in `compose-field-notes.cjs` — paper/ink/teal/midnight, Estedad display, Vazirmatn body, stamps, slips, ledgers, custom line diagrams. Vary slide anatomy; never ship the same card skeleton on every slide.

## Caption formula

- **Line 1:** concrete hook/scene; repeats the cover tension in a fresh way (not copy-paste).
- **Lines 2–4:** short narrative/diagnosis with specific details, varied sentence length.
- **Value:** the list, questions or script from the carousel in prose/list form; each item should add something beyond the slide.
- **Boundary:** honest limit or demo note if relevant (no fake claims).
- **Action:** one natural next step — save/forward/question; no generic “link in bio” as the only payoff.
- **Hashtags:** 0–3 topical tags at the end; house style 3. Avoid hashtag walls and unrelated trending tags.

## Morvariz content pillars

1. **Field notes / stories from the handoff** — plausible lab-clinic failure modes told as short stories, then reduced to a practical principle (lost versions, unclear shade, urgent orders, rework accounting, delivery proof, quality release warnings, financial reconciliation).
2. **Bench checklists** — questions to ask a lab, things to close before an urgent order, what each case station should record, what to send with a scan/impression. High save potential.
3. **Operating maps** — one-record flow, six stations, what each role sees, what stays on the case. Product POV without UI screenshots.
4. **Contrarian/clear positions** — “release is a decision, not a checkbox”, “urgent means clear, not incomplete”, “the lab doesn’t lose cases in production, it loses them in handoffs”. Never attack competitors or make clinical outcome claims.

## Scheduling and approval (Morvariz Social Studio)

- Policy source of truth: `tools/social-studio/config/calendar-policy.json` and `platforms.json`.
- Instagram: 1 post/day, max 4/week; allowed Tehran windows Sat/Sun 11:00–13:00 and Tue/Thu/Sat 19:00–21:00; approval expires after 72h.
- Stage drafts as `validated`; approve near the scheduled time; live publishing also requires Meta credentials, `config/accounts.json`, `runtime/LIVE_ENABLED`, target confirmation and no `runtime/PAUSED` / `DRY_RUN`.

## Measure and iterate

Track saves, shares and watch-through / carousel completion first, then reach and profile actions. Compare covers/hooks for the same pillar on later posts; keep the visual system stable while testing one variable at a time. Delete repeated or low-signal formats rather than adding more. Never promise or report fabricated metrics.
