---
name: anti-slop-instagram
description: Design, write, audit and stage Morvariz Instagram content that avoids AI slop and is built for reach and saves. Use for carousels, single posts, captions, covers, alternative/editorial visual systems, or whenever content feels generic, templated, screenshot-based or over-polished. Combines the anti-slop repositories in references/sources.md with Instagram carousel craft and the tools/social-studio validation pipeline.
---

# Anti-slop Instagram content

This skill exists because screenshot + big headline + rounded card is a template, not content. It turns an idea into an editorial Instagram carousel that a specific dental audience would save or forward, then checks it against the same rules we use for the product UI.

**Honest limit:** no playbook guarantees 100M views. Reach is a distribution outcome. What this skill can control is the part that raises the odds: a sharp hook, one useful idea, readable slides, a clear share trigger, zero fake claims and a distinct visual identity.

## Workflow

### 1. Write the content brief before designing

Answer these in order. If any answer is empty, stop and fix the idea first.

- **Audience moment:** who is looking, and at what exact moment? (e.g. a clinic calling the lab on Tuesday afternoon about a changed shade)
- **One idea:** what single sentence should the viewer remember? If it needs two, it is two posts.
- **Point of view:** what do we claim that is true for Morvariz and that a generic lab app page could not say? Avoid neutral marketing copy.
- **Utility:** what does the viewer get — a checklist, question list, diagnostic map, script, mental model? “Awareness” alone is not utility.
- **Visual metaphor:** what can be drawn as a diagram, typographic composition or physical object (paper slips, ledger, stamp, route map) instead of a UI screenshot?
- **Evidence boundary:** what is a real product capability, what is a demo scenario, and what must be labelled as synthetic data? Never invent counts, studies, testimonials, awards or outcomes.

### 2. Write the copy with anti-slop rules

Read `references/anti-slop-playbook.md` for the full synthesis. Minimum bar:

- Specific nouns and real workflow details beat adjectives. Delete “راهکار یکپارچه”, “تجربهٔ بین‌ظیر”, “هوشمند”, “بهینه” unless literally true and needed.
- Vary sentence length and sentence type. Do not default to rule-of-three lists, staccato three-sentence drama, “این فقط X نیست، Y است” contrasts, or “نه تنها… بلکه…”.
- No fake specificity: no invented percentages, counts of customers/cases, time savings, awards or testimonials. Demo scenario details must be visibly labelled نمایشی/ساختگی.
- No clinical diagnosis/treatment claims, no guarantees, no urgency bait, no competitor attacks. Guardrails in `tools/social-studio/config/guardrails.json` are the hard ceiling.
- Captions: first line is a concrete hook that earns the tap; then story/context, then the useful list or insight, then one natural action (save/send/check), then 0–3 topical hashtags. No markdown headers, no emoji bullet rows, no hashtag walls, no “لینک بایو” as the only reason to care.
- Hashtags: 3 focused tags is the house style; hard limit comes from `platforms.json` (8) and brand rules.

### 3. Design the visual system, not a template

Read the visual and structural sections in `references/anti-slop-playbook.md`. For this repo, use the **CASE ROOM / اتاق پرونده** system in `Morvariz-Content-Studio/00-Brand-System/templates/compose-case-room.cjs` + `case-room-data.cjs`:

- 1080×1350 (4:5), JPEG, newsprint grain, **Lalezar** display + **Shabnam** body. Do not default back to Estedad/Vazirmatn or techy monospace meta labels.
- Riso/zine palette: warm newsprint `#F3EBDD`, ink `#171512`, paper `#FBF5EA`; three volume accents: Vol 1 vermilion `#E4491F`, Vol 2 deep teal `#0E6B63`, Vol 3 ochre `#C8891B` (with cream or ink foreground chosen for contrast).
- Every post is a numbered 10-slide zine episode grouped into three volumes ("دفتر اول/دوم/سوم", 6 episodes each): cover, cold-open scene, evidence clipping, comparison slips, hand-drawn cause map, typographic cost poster, rule page, Morvariz notebook ledger, bench card, closing. Rough inked SVG motifs, torn/tape paper collage, halftone dots, no screenshots, no rounded SaaS cards, no dark blueprint grids.
- Keep the volume identity and series structure stable; vary motifs, evidence visuals, layouts and cover compositions between episodes. Avoid repeating the same skeleton feel — rotate cut-paper placement, image tone, and visual anchors.
- Typography sizes at 1080px: body ≥ 22–30px, headings 45–130px, display hooks up to 236px only when auto-fit avoids clipping. Each slide carries one beat and must read on a phone.
- Keep the current theme and 10-slide rhythm; do not regress to screenshot + headline cards.

### 4. Use Instagram format mechanics

- **Carousel 10 slides, 1080×1350, 4:5.** CASE ROOM episodes use ten fixed beats: cover → cold open → evidence A → comparison → root-cause map → cost poster → rule → Morvariz record → bench card → closing. Every slide must carry one beat; if a beat has nothing specific, cut words or the beat, do not add filler.
- Write the caption as the expanded article, not a repeat of the slides; the slides are the visual summary.
- Keep approval expiry in mind: approvals expire after 72h. The current campaign runs every 3 hours (8/day, 180-minute minimum gap, all-day windows) configured in `config/platforms.json` and `config/calendar-policy.json`; `publish-due.mjs` releases approved due posts and every safety gate still applies.
- Add per-slide `altText` on assets and a summary `altText` per locale; all four locales (fa/en/ar/de) are required by guardrails even when Instagram publishes only fa.

### 5. Verify before staging

1. `node tools/social-studio/scripts/validate.mjs --file tools/social-studio/content/drafts/<id>.json` — must pass with zero violations.
2. `node .agents/skills/anti-slop-instagram/scripts/slop-audit.mjs --file tools/social-studio/content/drafts/<id>.json` — must pass with no errors (warnings should be read and resolved or explained).
3. Render slides and visually inspect every slide at full size (and as a contact sheet). Check overflow, awkward line breaks, unreadable micro-copy, contrast, and Arabic/Persian letter joins. Re-render if any slide changes.
4. Stage with `node tools/social-studio/scripts/stage-instagram-draft.mjs --file <draft> --identity <review-identity>` while Meta credentials are missing; after configuring `config/accounts.json`, re-stage validated posts with the real account identity before approval.
5. Rebuild review page (`build-review.mjs`) and run `smoke.mjs` / `prove-dryrun.mjs` when the pipeline scripts changed. Live publish stays fail-closed until `LIVE_ENABLED` and target confirmation exist.

### 6. Keep the series alive

The 3-hour automation drafts the next episode from actual product capabilities and the content pillars in `references/instagram-reach-playbook.md`, following the CASE ROOM data model. Before creating a new post, list existing drafts in `tools/social-studio/content/drafts/` and episodes in `case-room-data.cjs`; avoid repeating a hook, motif, failure mode or rule. Reuse the CASE ROOM visual system and 10-slide rhythm, not a screenshot template.

## Files in this skill

- `references/anti-slop-playbook.md` — synthesized rules from the source repositories.
- `references/instagram-reach-playbook.md` — carousel structure, hooks, captions, pillar ideas, measurement (with honest limits).
- `references/sources.md` — the source repositories, what each contributed, and links.
- `scripts/slop-audit.mjs` — deterministic warning scanner for captions/hashtags.
- `Morvariz-Content-Studio/00-Brand-System/templates/compose-case-room.cjs` + `case-room-zine-style.cjs` + `case-room-data.cjs` / `case-room-data-extra.cjs` — current 18-episode CASE ROOM zine renderer (3 volumes × 6 episodes × 10 slides).
- `tools/social-studio/scripts/publish-due.mjs` — publishes approved posts whose `scheduledAt` is due (all publish gates still enforced).
- `tools/social-studio/scripts/stage-instagram-draft.mjs` — stages drafts into `calendar.json` as validated.

## Hard no

- No screenshot + text overlay carousels as a default.
- No fabricated metrics, customer stories, quotes, certifications, clinical outcomes or “100M views” promises.
- No copying full source repositories into the repo; keep their rules distilled and linked.
