# MORVARIZ CASE ROOM — Creative Redesign Execution Plan (main agent)

Source (read-only, never overwrite): `Morvariz-CaseRoom-18x10.zip` (50.5 MB, 308 entries)
+ extracted copy `Morvariz-CaseRoom-18x10/` (untracked, user workspace — do not delete).
Current production sources: `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/`
(18×10 JPEG q97), drafts in `tools/social-studio/content/drafts/*case-room*.json`,
data in `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data*.cjs`,
renderer `compose-case-room.cjs` + `case-room-zine-style.cjs`.
Previous audit evidence: `Morvariz-Content-Studio/05-Audits/case-room-redesign/` (ep-01..18, font-system, qa).

Final deliverable (separate tree, originals preserved):
`deliverables/MORVARIZ-CASE-ROOM/` per master prompt §10, plus
`docs/creative-redesign/` reports. Final ZIP built by main agent at integration.

Freeze rules for subagents: owned output path ONLY; shared/renderer/data/draft/image
files read-only; no git ops; no secrets; no downloads except Agent 06 web research;
no AI image generation (service unavailable/billing — documented limitation);
no fabricated capabilities, metrics, testimonials, or competitor assets.

## 20 role agents

| # | Role | Owned output |
|---|---|---|
| 01 | Creative Director | `docs/creative-redesign/00-source-audit.md` + `16-storyboard.md` |
| 02 | Brand Strategist | `docs/creative-redesign/02-brand-and-design-system.md` |
| 03 | Persian Typography Specialist | `docs/creative-redesign/03-typography-system.md` + `specimens/` |
| 04 | Persian Copywriter | `docs/creative-redesign/04-persian-captions-revised.md` |
| 05 | Dental Laboratory Specialist | `docs/creative-redesign/05-dental-accuracy.md` |
| 06 | Dental Technology Researcher | `docs/creative-redesign/01-international-benchmark.md` |
| 07 | 3D Artist (Three.js) | `docs/creative-redesign/3d-specimens/` |
| 08 | Vector Illustrator | `docs/creative-redesign/06-vector-system.md` + `vector-specimens/` |
| 09 | Photographer / Image Director | `docs/creative-redesign/07-photography-direction.md` |
| 10 | Editorial Designer | `docs/creative-redesign/08-editorial-layout-system.md` |
| 11 | Social Media Strategist | `docs/creative-redesign/09-instagram-strategy.md` |
| 12 | English Editor | `docs/creative-redesign/10-captions-en-revised.md` |
| 13 | Arabic Editor | `docs/creative-redesign/11-captions-ar-revised.md` |
| 14 | German Editor | `docs/creative-redesign/12-captions-de-revised.md` |
| 15 | Production Engineer | `docs/creative-redesign/scripts/qa-check.mjs` |
| 16 | Visual QA Specialist | `docs/creative-redesign/13-visual-qa.md` + `visual-qa/` sheets |
| 17 | Accessibility Reviewer | `docs/creative-redesign/14-accessibility-alttexts.md` |
| 18 | Final Creative Reviewer | `docs/creative-redesign/15-final-review-challenges.md` |
| 19 | Asset Manager | `docs/creative-redesign/asset-manifest.json` |
| 20 | Delivery Manager | `docs/creative-redesign/EXECUTION-LOG.md` |

## Main-agent integration after reports

1. Pilot: CR-001 + CR-004 + CR-017 in new v2 renderer/layout system; visual review.
2. Apply system to remaining 15; per-episode plans under `docs/creative-redesign/carousel-plans/`.
3. Rewrite captions from Agents 04/12/13/14 into data; rebuild drafts.
4. Automated QA (Agent 15 script) + visual QA contact sheets; fix rejects.
5. Build `deliverables/MORVARIZ-CASE-ROOM/` + `FINAL-REPORT.md` + final ZIP; commit/push.
