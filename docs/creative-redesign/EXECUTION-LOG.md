# MORVARIZ CASE ROOM — Creative Redesign Execution Log (Agent 20, Delivery Manager)

Plan of record: `docs/creative-redesign/EXECUTION-PLAN.md` (20 role agents, freeze rules, pilot-first integration).
Format follows the previous fan-out: `Morvariz-Content-Studio/05-Audits/case-room-redesign/FANOUT-PLAN.md`.
This file is the single owned output of Agent 20. No other file was written by this agent.

## Verification snapshot (read-only, at time of writing)

- Branch `main`, HEAD `3da14f6 feat(content): deliver downloadable Case Room zip at JPEG quality 97`.
  Prior commits: `3fd3a7d` (20-agent anti-slop redesign integrated), `09153ee` (riso zine rebuild),
  `f42c525` (series launch, 3h cadence).
- Working tree: clean except untracked `Morvariz-CaseRoom-18x10/` (extracted source copy, 289 files,
  ~51.9 MB — user workspace, never delete, never commit) and `docs/creative-redesign/`.
- `docs/creative-redesign/` on disk: **only `EXECUTION-PLAN.md`** (3.4 KB) plus this log.
  No `00-*.md` … `16-*.md`, no `specimens/`, `3d-specimens/`, `vector-specimens/`, `scripts/qa-check.mjs`,
  `visual-qa/`, `carousel-plans/`, or `asset-manifest.json` exist yet. `deliverables/` does not exist.
- Predecessor evidence (previous fan-out, committed): `05-Audits/case-room-redesign/` holds
  `ep-01…ep-18`, `font-system.md`, `specimens-font/` (7 PNGs), `qa-antislop-and-pack.md`, `INTEGRATION-BRIEF.md`.
- Current production sources verified present: 180 JPEGs under
  `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/` (~51.8 MB), 18 drafts under
  `tools/social-studio/content/drafts/*case-room*.json`, `case-room-data.cjs` + `case-room-data-extra.cjs`,
  renderer `compose-case-room.cjs` / `case-room-zine-style.cjs`.
- Source archive `Morvariz-CaseRoom-18x10.zip` (50.5 MB) exists and **is git-tracked** (commit `3da14f6`);
  `.gitignore` has no zip/deliverables rule. See risk R3.
- Tooling verified: Node `v26.4.0` present; `three` not installed at repo root; **Blender absent**
  (not on PATH, no install directory). See risks R1–R2.
- Master-prompt text and its §10 deliverable tree were **not found anywhere in the repo** (searched).
  The 13 phases below are therefore reconstructed from the EXECUTION-PLAN ownership map + integration
  steps, and the §10 tree must be taken from the master prompt held by the main agent, not from this repo.

Status vocabulary: `DONE` = output file verified on disk in this snapshot · `IN_PROGRESS` = started,
partial output verified · `PENDING` = no output verified on disk yet · `BLOCKED` = cannot proceed
without an external change. Parallel agents may land files after this snapshot — re-verify existence
at the integration gate before trusting any status here.

## 1. Master progress checklist — 13 phases

| # | Phase (reconstructed, see note above) | Owning agent(s) → output | Status | Evidence |
|---|---|---|---|---|
| 1 | Source audit & storyboard | 01 → `00-source-audit.md`, `16-storyboard.md` | PENDING | Neither file on disk. Predecessor audit exists in `05-Audits/case-room-redesign/` (prior fan-out, DONE there — not this phase's output). |
| 2 | International benchmark | 06 → `01-international-benchmark.md` | PENDING | File absent. Only agent permitted web research/downloads (freeze rule). |
| 3 | Brand & design system | 02 → `02-brand-and-design-system.md` | PENDING | File absent. |
| 4 | Persian typography system | 03 → `03-typography-system.md` + `specimens/` | PENDING | File/dir absent. Predecessor `font-system.md` + specimens DONE in old tree. |
| 5 | Persian captions (revised) | 04 → `04-persian-captions-revised.md` | PENDING | File absent. Current live FA captions are in `case-room-data*.cjs` (unchanged). |
| 6 | Dental accuracy review | 05 → `05-dental-accuracy.md` | PENDING | File absent. Holds veto over Phases 5/10 wording at integration. |
| 7 | Visual assets: vector system, 3D specimens, photography direction | 08 → `06-vector-system.md` + `vector-specimens/`; 07 → `3d-specimens/`; 09 → `07-photography-direction.md` | PENDING | All absent. Blender absent (R2); image generation unavailable (R1) — specimens must be Three.js/vector/typographic only. |
| 8 | Editorial layout system | 10 → `08-editorial-layout-system.md` | PENDING | File absent. Consumes Phases 3–7 outputs; pilot cannot finalize without it. |
| 9 | Instagram strategy & cadence | 11 → `09-instagram-strategy.md` | PENDING | File absent. Draft dates prove 8/day scheduling on 2026-12-28/29 (see R4) — strategy justification not yet on disk. |
| 10 | Multilingual captions EN / AR / DE | 12/13/14 → `10-…-en-…md`, `11-…-ar-…md`, `12-…-de-…md` | PENDING | All absent. |
| 11 | Production engineering (automated QA) | 15 → `scripts/qa-check.mjs` | PENDING | Script absent. Integration QA step is blocked on it. |
| 12 | Visual QA, accessibility & final creative review | 16 → `13-visual-qa.md` + `visual-qa/`; 17 → `14-accessibility-alttexts.md`; 18 → `15-final-review-challenges.md` | PENDING | All absent. 16 needs rendered slides, so it necessarily follows the pilot render. |
| 13 | Integration & delivery | 19 → `asset-manifest.json`; 20 → this log; main agent → pilot, all-18, `deliverables/MORVARIZ-CASE-ROOM/`, `FINAL-REPORT.md`, ZIP, commit | IN_PROGRESS | `EXECUTION-PLAN.md` DONE; this log DONE on write. Manifest, `deliverables/`, FINAL-REPORT, new ZIP, commit: all absent → phase not DONE. |

Honest summary: **0 of 13 phases DONE, 1 IN_PROGRESS (Phase 13 scaffolding), 12 PENDING** at snapshot.
Everything upstream of integration depends on Agents 01–19 landing their owned files; none had landed
in `docs/creative-redesign/` when verified. Do not report progress beyond this table without re-listing the directory.

## 2. Dependency graph (what blocks what)

```
01 source audit ─┐
06 benchmark ────┤
02 brand system ─┼─► 08 editorial layout ─► PILOT render (001/004/017) ─► visual review ─► ALL-18 render
03 typography ───┤        ▲                        │                                      │
05 dental acc. ──┴─ veto ─┤                        └─► 16 visual QA (needs renders)       ▼
04 FA captions ─── veto ─┘ (pilot text)                                    caption rewrite into data
07/08/09 visuals ──► 08 (motifs/imagery; pilot may start text-only, assets marked TODO)
12/13/14 EN/AR/DE ─► caption rewrite (all four locales must land before data rewrite)
11 IG strategy ────► cadence decision at publish (does not block render; blocks scheduling sign-off)
15 qa-check.mjs ───► automated QA gate ──► fix rejects ──► 16/17/18 sign-off
19 manifest ───────► deliverables tree assembly ─► FINAL-REPORT ─► ZIP ─► commit
20 this log ───────► (informational; blocks nothing — re-verify at gate)
```

Hard blocks for main-agent integration:
- **Pilot render** is blocked by finalized 02 + 03 + 08 (+ 05 veto on pilot episode wording).
  07/08/09 visual assets block *final* pilot approval, not a text/layout pilot explicitly marked provisional.
- **All-18 render** is blocked by pilot visual review passing.
- **Caption/data rewrite** is blocked by 04 + 12 + 13 + 14 all landed and 05 accuracy clearance.
- **QA gate** is blocked by 15's script existing and passing; visual QA (16) additionally needs renders.
- **Deliverables/ZIP/commit** blocked by QA pass + 19 manifest + FINAL-REPORT; also blocked on the
  R3 decision (tracked-ZIP policy) taken *before* staging anything.

## 3. Integration runbook for the main agent

1. **Gate check.** Re-list `docs/creative-redesign/`; update §1 statuses from disk evidence only.
   Confirm no agent output overwrote shared files (renderer/data/drafts still match HEAD unless main agent changed them).
2. **Pilot — CR-001 + CR-004 + CR-017** in the new v2 layout system (EXECUTION-PLAN step 1).
   Inputs: 02 brand, 03 typography, 08 layout, 05-cleared wording for these three episodes,
   prior `ep-01/ep-04/ep-17` specs as reference. Render, eyeball at full size, fix overflow/contrast.
   Exit criteria: pilot visually approved; unresolved items listed, not silently dropped.
3. **Roll out to remaining 15 episodes**; write per-episode plans under `docs/creative-redesign/carousel-plans/`.
   Re-render all 180 slides into the *new* tree only — never overwrite production sources in place.
4. **Caption rewrite.** Port Agents 04/12/13/14 (FA/EN/AR/DE) into `case-room-data*.cjs`; rebuild all 18 drafts.
   Keep 05's accuracy veto: any dental claim flagged there stays out until resolved.
5. **QA.** Run Agent 15's `qa-check.mjs` on all 18; produce Agent 16 contact sheets; apply 17 alt-texts and
   18's challenges. Fix rejects and re-run — zero-error gate, same discipline as the previous
   `validate.mjs` + `slop-audit.mjs` pass (`3fd3a7d`). No fabricated metrics/testimonials/capabilities anywhere.
6. **Build `deliverables/MORVARIZ-CASE-ROOM/`** per master prompt §10 (from the main agent's copy of the
   prompt — §10 is not in this repo), plus `docs/creative-redesign/FINAL-REPORT.md` from Agent 19's manifest.
   FINAL-REPORT must carry the limitation list (R1/R2/R4) explicitly.
7. **ZIP.** Build the delivery ZIP outside git-tracked paths first; decide R3 policy (below) before adding it.
   Verify ZIP entry count/sizes against the manifest (expected scale: 180 slides × 4 locales as applicable per §10).
8. **Commit checklist.** `git status` review (no secrets, no `Morvariz-CaseRoom-18x10/` extracted copy,
   no stray binaries); stage only intended paths; confirm `.gitignore` covers the new ZIP if policy says so;
   commit with a `feat(content):` message matching repo history; push; verify raw asset URLs resolve
   (mirrors previous fan-out step 6). Originals in `03-Processed-Assets/` and the source ZIP remain untouched.

## 4. Risk register

| ID | Risk | Evidence (verified) | Impact | Mitigation / owner |
|---|---|---|---|---|
| R1 | AI image generation unavailable | EXECUTION-PLAN freeze rule: "service unavailable/billing — documented limitation". Not re-probed by this agent (no generation attempted). | No generated photography/illustration; Phase 7 relies on vector/Three.js/typography. | Accept as documented limitation; FINAL-REPORT states it. Agent 09 direction doc must not promise generated assets. |
| R2 | Blender absent | Verified: `blender` not on PATH; no `Blender Foundation` install dir. Agent 07's brief is Three.js regardless. | No Blender renders possible; any Blender-based specimen would be fabricated. | Agent 07 delivers browser/Three.js specimens only; QA (16/18) rejects Blender claims. Node v26.4.0 is available for tooling. |
| R3 | ZIP-in-git bloat | `Morvariz-CaseRoom-18x10.zip` (50.5 MB) is **tracked** (`3da14f6`); `.gitignore` silent on zips. A second delivery ZIP doubles this; extracted copy adds another 51.9 MB untracked. | Repokeeps growing ~50 MB per delivery; slow clones; accidental commit of extracted copy. | Main-agent decision *before* step 7: either git-ignore + external artifact/release hosting, or one tracked ZIP replaced (not duplicated). Never stage `Morvariz-CaseRoom-18x10/`. |
| R4 | Cadence 8/day vs Instagram limits | Verified scheduling: drafts dated 2026-12-27×2, 12-28×8, 12-29×8; commit `f42c525` "3h publishing cadence". Actual platform limits were **not verified** in this session — any specific limit/reach claim is unverified. | Over-posting/reach-suppression risk is asserted nowhere with evidence; publishing 8/day on assumption alone is ungrounded. | Agent 11's strategy doc must evidence the cadence or revise it before any publish scheduling. This log asserts no limit figure. |
| R5 | Unverified capability claims | Freeze rules forbid fabricated capabilities/metrics/testimonials/competitor assets; no agent output existed at snapshot to audit. | Hero-copy or FINAL-REPORT claims could outrun what the product/renderer actually does. | 05 accuracy veto + 15 script checks + 18 challenge review; FINAL-REPORT lists limitations (R1/R2/R4) verbatim. |
| R6 | Master prompt (§10 tree) absent from repo | Searched repo: no master-prompt file; only reference is EXECUTION-PLAN lines 12/51. | `deliverables/` structure cannot be validated from repo evidence; phase names in §1 are reconstructed. | Main agent builds §10 from its own prompt copy and records any deviation in FINAL-REPORT. |
| R7 | Status staleness | Snapshot taken while parallel agents run; `docs/creative-redesign/` held only the plan at verification time. | §1 statuses may lag reality within minutes. | Re-verify by directory listing at the integration gate (runbook step 1); never quote this table as live status. |
| R8 | Source-copy contamination | Extracted `Morvariz-CaseRoom-18x10/` untracked, 289 files; source ZIP tracked. | Accidental commit or overwrite of read-only originals. | Commit checklist in runbook step 8; originals preserved untouched per EXECUTION-PLAN. |
