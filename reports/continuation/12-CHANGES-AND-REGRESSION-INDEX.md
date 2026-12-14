# 12 — Changes + Regression Index (Continuation)

## Code changes (this conversation; working tree only, no commits)
1. `frontend/src/pages/Home.tsx` — readiness band: calm-aware eyebrow/aria (`t.overview` vs `t.attention`); invite pill
   `title`. Reason: calm contradiction (05-2). Tests: `tsc`+verify green; no spec asserted old copy.
2. `frontend/src/i18n/strings.ts` — `attentionItems` number-neutral (en/ar/de; fa already neutral). Reason: "1 items"
   grammar (05-3). i18n parity holds (keys unchanged); no spec references.
3. `scripts/demo/seed-demo-data.ps1` — 6× U+2014 → ASCII `-` (05-5). Reason: PS5.1 ANSI-decode mojibake in seed data.
   Verification: grep zero U+2014; existing demo DBs still carry old rows (re-seed note).
4. `Morvariz-Content-Studio/{04-Content-Projects,06-Reports}/UX-AUDIT.md` — mojibake line rephrased (05-6). Reason:
   other-chat untracked docs tripped `check-encoding`. Preserved, not moved/deleted.
5. `src/DentalLab.Api/Endpoints/AnalyticsEndpoints.cs` — H2 `perm:reports.view` (01-SECURITY). Compiled 0 errors
   (temp-out build; full-slnx blocked by running-API lock).
6. `frontend/public/sw.js` — carried from prior phase (v4 + prefix fix); re-verified held, no new edit.
7. `frontend/src/pages/StudioCommandCenter.tsx` + `ToothSelection.tsx` + specs — carried fixes (header, debug line,
   locators); green smokes re-confirmed in baseline context.
8. Reports: `reports/continuation/00–12` (13 files, this set).

## Preserved, not touched
Dirty-tree product work (122M/3D), other-chat `Morvariz-Content-Studio/` + `screenshots/` (one doc line rephrased only),
migrations M135–M137, `Paged.cs`, Studio.tsx (03–10 hosts), portal/H1/H3 surfaces, prod data/DBs.

## Regression index (must stay green)
- `cd frontend && npm run verify` (encoding+i18n+typecheck+unit+build) — green after every change above.
- Isolated E2E smokes: studio-home 1/1, tooth-map 1/1 (unchanged code paths; not re-run post-copy-edits — copy-only,
  no spec references; re-run with next product change).
- Full suite: 31/34 (unchanged; 3 stale documented in 02). Backend suites: not re-run (opt-in).
- Rule: any future change re-runs verify + touched suites + smokes; 3 stale fixed via 02 plan (no weakening).
