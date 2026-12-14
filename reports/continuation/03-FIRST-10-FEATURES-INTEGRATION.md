# 03 — First-10 Features Integration (Continuation Delta)

Base: `reports/finalization/FIRST-10-FEATURES-AUDIT.md` (still accurate for 03–10). This report records ONLY what changed
in the continuation phase. Wire-or-remove default = WIRE (nothing deleted; nothing declared obsolete).

## Item 01 — Command Center: PARTIAL → PARTIAL (closer)
- Changes: stale header comment corrected (wired); smoke spec kept green (1/1 re-verified on isolated stack).
- UX fixes on its surface: none needed (panels already five-state). Its data source (Home band) fixed, see 05.
- Still open: nav/meta entries, unique title (`t.overview` collision), cross-links, OverviewCards fan-out, extended spec
  (data/totals/deep-link/empty/error/permission). E2E: smoke only.

## Item 02 — Tooth Selection: PARTIAL → PARTIAL (closer)
- Changes: host page debug line → `t.empty`; route `/org/:orgId/tooth-map` kept; smoke spec green 1/1
  (data-tooth locator + aria-pressed assertion — behavior-proof, not text-match).
- Still open: Studio mount (barrel contract ready), nav/meta, write-back decision, full E2E (multi/dentition/invalid/
  case-switch/RTL). 3D stays model-level by design (no segmentation — honest).

## Items 03–10: NOT VERIFIED (unchanged)
- No wiring attempted this phase (deliberate sequencing: security + E2E + UXScreenshot + baseline first; Studio.tsx
  untouched to protect 04–10 readers and the dirty tree). Unit suites remain green per builders (176/24/39/24/28/37/35/55).
- Blocker honesty: each needs host mount + per-pane/model/viewport integration + route/nav + E2E + browser proof.
  `integration.ts` adapters are call-ready; zero call sites today.

## Matrix (ID / name / frontend / backend / DB / E2E / final / blocker)
- 01 Command Center / PARTIAL / reuse-verified / none-needed / smoke-1/1 / PARTIAL / nav+fanout+spec-depth.
- 02 Tooth Selection / PARTIAL / reuse-verified / none / smoke-1/1 / PARTIAL / Studio mount+writeback+spec-depth.
- 03 Exploded View / unit-only / n/a / n/a / none / NOT VERIFIED / host mount+guides+E2E.
- 04 Clipping / unit-only / n/a / n/a / none / NOT VERIFIED / host mount+material proof+E2E.
- 05 Mesh Modes / unit-only / n/a / n/a / none / NOT VERIFIED / host mount+render proof+E2E.
- 06 Multi-Layer / unit-only / n/a / n/a / none / NOT VERIFIED / host mount+layer bridge+E2E.
- 07 Measurements / unit-only / reuse-endpoints / n/a / none / NOT VERIFIED / host mount+picking+E2E.
- 08 Surface Analysis / unit-only / n/a / n/a / none / NOT VERIFIED / host mount+region+E2E.
- 09 Transform/Align / unit-only / n/a / n/a / none / NOT VERIFIED / host mount+gizmo+E2E.
- 10 Multi-Viewport / unit-only / n/a / n/a / none / NOT VERIFIED / host mount+multi-pane+E2E.
- Integrated workflows A–E: NOT VERIFIED (cannot run until mounts land).

## Rule restated
No unit-only module is presented as a user-facing feature. DONE requires: spec + logic + backend (where needed) +
real UI + nav + data + perms + states + RTL + tests + live workflow + evidence (Section 5 DONE list).
