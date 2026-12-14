# MP01 Audit (Phase 0–1)

## Route inventory
43 org routes (App.tsx) + portal (3) + auth (7) + landing. 39 nav dests + 4 detail routes (cases/:id, chart, job-pack, clinics/:id, catalog/:id). Groups per Batch107 IA (8 groups). All routes open real pages (Batch109 verified).

## UX problems found (evidence-backed)
1. **P1 — Page eyebrows contradicted navigation IA**: ~26 pages showed generic `COMMERCIAL`/`ORGANIZATION` eyebrows (e.g. Production page labeled COMMERCIAL, Assets labeled ORGANIZATION). Users could not map page → nav group. FIXED in Wave 1 (eyebrow = owning nav-group title, all 4 locales, no new keys).
2. **P3 — No breadcrumb component**: context carried by eyebrows + active nav + back-links. Evaluated; deferred (40-page integration + RTL + tests outweighs gain on an already-oriented tree).
3. P2 — Studio pins/annotations local-only (labeled; Post-V1 per Batch109). P2 — mobile heavy-authoring desktop-grade (disclosed). P2 — ar/de unverified.

## Visual problems
None structural: spacing/typography/density already governed by shared kit + tokens (Batch109 audit). Baseline PNGs (15) confirm consistent headers, honest empty states, gated actions with reasons.

## Workflow friction (traced 16 journeys on Demo + Test)
No blocking friction: intake→invoice path complete; next actions explain gates ("Requires an accepted case…"); filters + saved views preserve context; back/forward/refresh safe. Minor: new-case entry is a page wizard (fine), not a dialog — no dialog evidence captured for wizard flows (deferred shot, not a defect).

## Inconsistent components / responsive / RTL / a11y
None found beyond the eyebrow issue: shared `ui.tsx` kit used everywhere; rail/drawer/bottom-nav verified 390/834/1440 EN+FA; reduced-motion + focus-restore in place; 44px targets.

## Prioritized list
P0: none. P1: eyebrows (done). P2: as above (documented, Post-V1). P3: breadcrumbs, decorative polish.
