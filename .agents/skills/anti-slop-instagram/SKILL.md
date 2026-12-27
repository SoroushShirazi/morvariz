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

Read the visual and structural sections in `references/anti-slop-playbook.md`. For this repo, start from the **Field Notes** system in `Morvariz-Content-Studio/00-Brand-System/templates/compose-field-notes.cjs`:

- 1080×1350 (4:5), JPEG, grain, Estedad display + Vazirmatn body + Manrope for Latin micro-labels.
- Palette: warm paper `#F2EDE3`, ink `#141413`, deep teal `#0E4F52`, midnight `#0B1B2B`, vermilion accent `#E2582B` (per-slide theme tokens).
- Editorial elements: top/bottom rails, page number, stamp, paper slips, tape, ruled ledger, custom line diagrams. No rounded SaaS cards, no shadows except flat offset print shadow, no gradients, no glass, no emoji icons, no stock 3D clay.
- Vary slide anatomy: cover, dialogue/paper slips, dark statement, checklist, diagram, ledger, closing. Do not put the same card layout on every slide.
- Minimum readable sizes at 1080px: body ≥ 36px, titles 74–150px, micro labels ≥ 22px. Keep the cover understandable as a thumbnail.
- Each slide carries one beat. If text needs more than ~60 Persian words, split the slide or cut words.

### 4. Use Instagram format mechanics

- Carousel 6–10 slides; 7–8 is the sweet spot for a useful idea. Slide 1 is the hook + visual promise; slide 2 delivers context immediately; middle slides deliver the value in 1 beat each; final slide lands the takeaway + specific share/save reason.
- Write the caption as the expanded article, not a repeat of the slides; the slides are the visual summary.
- Keep approval expiry in mind: approvals expire after 72h; schedule according to `config/calendar-policy.json` (Instagram 1/day, 4/week, allowed Tehran windows).
- Add per-slide `altText` on assets and a summary `altText` per locale; all four locales (fa/en/ar/de) are required by guardrails even when Instagram publishes only fa.

### 5. Verify before staging

1. `node tools/social-studio/scripts/validate.mjs --file tools/social-studio/content/drafts/<id>.json` — must pass with zero violations.
2. `node .agents/skills/anti-slop-instagram/scripts/slop-audit.mjs --file tools/social-studio/content/drafts/<id>.json` — must pass with no errors (warnings should be read and resolved or explained).
3. Render slides and visually inspect every slide at full size (and as a contact sheet). Check overflow, awkward line breaks, unreadable micro-copy, contrast, and Arabic/Persian letter joins. Re-render if any slide changes.
4. Stage with `node tools/social-studio/scripts/stage-instagram-draft.mjs --file <draft> --identity <review-identity>` while Meta credentials are missing; after configuring `config/accounts.json`, re-stage validated posts with the real account identity before approval.
5. Rebuild review page (`build-review.mjs`) and run `smoke.mjs` / `prove-dryrun.mjs` when the pipeline scripts changed. Live publish stays fail-closed until `LIVE_ENABLED` and target confirmation exist.

### 6. Keep the series alive

The weekly automation drafts the next post from actual product capabilities and the content pillars in `references/instagram-reach-playbook.md`. Before creating a new post, list existing drafts in `tools/social-studio/content/drafts/` and avoid repeating a hook, visual metaphor or checklist. Reuse the Field Notes visual system, not the same slide skeleton.

## Files in this skill

- `references/anti-slop-playbook.md` — synthesized rules from the 10 source repositories.
- `references/instagram-reach-playbook.md` — carousel structure, hooks, captions, pillar ideas, measurement (with honest limits).
- `references/sources.md` — the 10 repositories, what each contributed, and links.
- `scripts/slop-audit.mjs` — deterministic warning scanner for captions/hashtags.
- `Morvariz-Content-Studio/00-Brand-System/templates/compose-field-notes.cjs` — the current Instagram carousel renderer.

## Hard no

- No screenshot + text overlay carousels as a default.
- No fabricated metrics, customer stories, quotes, certifications, clinical outcomes or “100M views” promises.
- No copying full source repositories into the repo; keep their rules distilled and linked.
